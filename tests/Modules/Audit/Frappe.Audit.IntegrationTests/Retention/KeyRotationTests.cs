using System.Text.Json;
using Frappe.Audit.IntegrationTests.Entries;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Npgsql;

namespace Frappe.Audit.IntegrationTests.Retention;

/// <summary>An old key is retired once nothing has it, and the audit keeps names for years.</summary>
[ClassDataSource<AuditJobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(AuditJobsApp.Key)]
public sealed class KeyRotationTests(AuditJobsApp app)
{
    private const string Job = "platform.reencrypt_personal_data";

    [Test]
    public async Task WhatAnOldKeyProtects_IsProtectedWithTheCurrentOne_AndSaysTheSame()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        var id = await WithOldKeyAsync(ana, tenant);

        var outcome = await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"SELECT concat_ws(' ', left(actor_name, 3), left(reason, 3), (SELECT string_agg(left(value, 3), ' ') FROM platform.audit_origins WHERE entry_id = entry.id)) FROM platform.audit_entries AS entry WHERE id = '{id}'"
                )
            )
            .IsEqualTo("k1: k1: k1: k1:");
        var entry = (await ana.ListAsync("?action=widgets.assemble_widget")).Single();
        await Assert.That(entry.GetProperty("actor").GetProperty("name").GetString()).IsEqualTo("ANA");
        await Assert.That(entry.GetProperty("reason").GetString()).IsEqualTo("She asked");
        await Assert.That(entry.GetProperty("device").GetString()).IsEqualTo("Chrome, Android");
        await Assert.That(await app.OriginOfAsync(id, tenant)).StartsWith("203.0.113.7|");
    }

    /// <summary>One value no key reads stays as it is, is told, and holds back nothing else.</summary>
    [Test]
    public async Task ValueNoKeyReads_StaysAsItIs_AndTheRestIsRenewed()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, actor_name)
            SELECT 'activity', now(), uuidv7(), 'change', 'success', '{tenant}', 'widgets.broken', uuidv7(), 'person', 'k0:AAAA' FROM generate_series(1, 501)
            """
        );
        var id = await WithOldKeyAsync(ana, tenant);

        var outcome = await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"SELECT left(actor_name, 3) FROM platform.audit_entries WHERE id = '{id}'"
                )
            )
            .IsEqualTo("k1:");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND actor_name = 'k0:AAAA'"
                )
            )
            .IsEqualTo(501);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_entries SET actor_name = NULL WHERE tenant_id = '{tenant}' AND actor_name = 'k0:AAAA'"
        );
    }

    /// <summary>An erasure of years of entries holds them for a while, and neither waits for the other for ever.</summary>
    [Test]
    public async Task ValueSomebodyHolds_IsLeftForTheNextRun()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        var id = await WithOldKeyAsync(ana, tenant);
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (
            var hold = new NpgsqlCommand(
                "SELECT 1 FROM platform.audit_entries WHERE id = $1 FOR UPDATE",
                connection,
                transaction
            )
        )
        {
            hold.Parameters.Add(new() { Value = id });
            await hold.ExecuteNonQueryAsync();
        }

        var held = await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None);
        await transaction.RollbackAsync();
        var free = await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None);

        await Assert.That(held).IsEqualTo(JobOutcome.Failed);
        await Assert.That(free).IsEqualTo(JobOutcome.Completed);
    }

    /// <summary>Whoever was erased between the read and the write is not brought back.</summary>
    [Test]
    public async Task ValueThatIsNotWhatWasRead_StaysAsItIs()
    {
        var tenant = await app.NewTenantAsync();
        using var ana = Reader.Of(app, tenant, Reader.Everything);
        await ana.AssembleAsync();
        var entry = (await ana.ListAsync("?action=widgets.assemble_widget")).Single();
        var id = entry.GetProperty("id").GetGuid();
        var place =
            $"ARRAY['activity'], ARRAY[(SELECT occurred_at FROM platform.audit_entries WHERE id = '{id}')], ARRAY['{id}'::uuid]";

        var renewed = await app.ScalarAsAuditorAsync<long>(
            $"SELECT platform.audit_renew_entries({place}, ARRAY['another'], ARRAY['k1:new'], ARRAY[NULL::text], ARRAY[NULL::text])"
        );
        var given = await app.ScalarAsAuditorAsync<long>(
            $"SELECT platform.audit_renew_entries({place}, ARRAY[(SELECT actor_name FROM platform.audit_entries WHERE id = '{id}')], ARRAY[NULL::text], ARRAY[NULL::text], ARRAY[NULL::text])"
        );

        await Assert.That(renewed).IsEqualTo(0);
        await Assert.That(given).IsEqualTo(0);
        var after = (await ana.ListAsync("?action=widgets.assemble_widget")).Single();
        await Assert.That(after.GetProperty("actor").GetProperty("name").ValueKind).IsEqualTo(JsonValueKind.String);
    }

    /// <summary>Writes an entry, and leaves it as it was before the key changed.</summary>
    private async Task<Guid> WithOldKeyAsync(Reader reader, TenantId tenant)
    {
        await reader.AssembleAsync();
        var entry = (await reader.ListAsync("?action=widgets.assemble_widget")).Single();
        var id = entry.GetProperty("id").GetGuid();
        string Old(string table, string column, string value) =>
            app.ProtectWithKey(AuditJobsApp.RetiredKey, tenant, $"platform.{table}", column, id, value);
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE platform.audit_entries SET actor_name = '{Old(
                "audit_entries",
                "actor_name",
                "ANA"
            )}', reason = '{Old("audit_entries", "reason", "She asked")}' WHERE id = '{id}';
            UPDATE platform.audit_origins SET value = '{Old(
                "audit_origins",
                "address",
                "203.0.113.7"
            )}' WHERE entry_id = '{id}' AND part = 'address';
            UPDATE platform.audit_origins SET value = '{Old(
                "audit_origins",
                "device",
                "Chrome, Android"
            )}' WHERE entry_id = '{id}' AND part = 'device';
            """
        );
        return id;
    }
}
