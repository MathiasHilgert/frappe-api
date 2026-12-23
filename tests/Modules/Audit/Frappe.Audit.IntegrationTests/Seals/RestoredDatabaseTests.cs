using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Audit.IntegrationTests.Operators;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;

namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>The database of a dump, with a chain of its own: what this does to it stays.</summary>
[ClassDataSource<SealsApp>(Shared = SharedType.PerClass)]
public sealed class RestoredDatabaseTests(SealsApp app)
{
    /// <summary>
    /// A dump brings the entries with the numbers of the transactions of another database. The ones this one has not reached
    /// would be taken for new when it does.
    /// </summary>
    [Test]
    public async Task DatabaseRestoredFromADump_StartsAgain_AndCoversWhatItBroughtOnce()
    {
        var tenant = await app.NewTenantAsync();
        // It was ten minutes ago, and the clock of the host that wrote it was half a minute ahead of the one that seals.
        await InsertAsync(tenant, "-570 seconds");
        await app.SealAsync();
        await InsertAsync(tenant, "0 seconds");
        var brought = await InsertAsync(tenant, "0 seconds");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_entries SET position = (pg_current_xact_id()::text::bigint + 40)::text::xid8 WHERE id = '{brought}'"
        );
        // The last seal speaks of another database, signed as it is: nothing else tells that this one is a copy.
        var last = await app.LastAsync();
        await SpeakOfAnotherDatabaseAsync(last, minutesAgo: 10);

        var before = await app.ProblemsAsync();
        var refused = await app.RunJobAsync("audit.seal_audit");
        var (exit, _) = await app.RunAsync("start-audit-again");

        // What was written here since then has numbers that seal speaks of, and is not taken for forged. The copy says what it
        // said before this test changed it.
        await Assert.That(before.Select(one => one.Problem)).IsEquivalentTo(["restored", "copy_differs"]);
        await Assert.That(refused).IsEqualTo(JobOutcome.Failed);
        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(await app.LastAsync()).IsEqualTo(last + 1);

        for (var one = 0; one < 5; one++)
            await app.WriteAsync(tenant);

        // A window of repetitions that ended before, and is told now.
        await InsertAsync(tenant, "-1 day");
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync("SELECT pg_current_xact_id(); SELECT pg_current_xact_id()");
        for (var one = 0; one < 5; one++)
            await app.WriteAsync(tenant);
        await app.SealAsync();

        await Assert
            .That((await app.ProblemsAsync()).Select(one => one.Problem))
            .IsEquivalentTo(["copy_differs", "before"]);
        var sealedEntries = await app.ScalarAsAuditorAsync<decimal>(
            "SELECT sum((part ->> 'entries')::bigint) FROM platform.audit_seals, json_array_elements(text::json -> 'parts') AS part WHERE run >= (SELECT max(run) FROM platform.audit_seals WHERE text::json ->> 'startedAgain' IS NOT NULL)"
        );
        var entries = await app.ScalarAsAuditorAsync<long>(
            "SELECT count(*) FROM platform.audit_entries WHERE position < (SELECT (text::json ->> 'to')::xid8 FROM platform.audit_seals ORDER BY run DESC LIMIT 1)"
        );
        await Assert.That(sealedEntries).IsEqualTo(entries);

        // Restored once more: the numbers of the first database are of others for a second time, and nothing was changed.
        await SpeakOfAnotherDatabaseAsync(await app.LastAsync(), minutesAgo: 0);
        await Assert
            .That((await app.ProblemsAsync()).Select(one => one.Problem).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["copy_differs", "before", "restored"]);
    }

    /// <summary>Straight to the table: what a widget does goes on afterwards, and would write more.</summary>
    private async Task<Guid> InsertAsync(TenantId tenant, string after)
    {
        var id = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type) VALUES ('access', now() + interval '{after}', '{id}', 'denied', 'denied', '{tenant}', 'widgets.late', uuidv7(), 'system')"
        );
        return id;
    }

    private async Task SpeakOfAnotherDatabaseAsync(long run, int minutesAgo)
    {
        var text = await app.ScalarAsAuditorAsync<string>($"SELECT text FROM platform.audit_seals WHERE run = {run}");
        // It covers more transactions than this one has had.
        var seal = JsonNode.Parse(text!)!;
        seal["database"] = $"{run}";
        seal["sealedAt"] = seal["sealedAt"]!.GetValue<DateTimeOffset>().AddMinutes(-minutesAgo);
        seal["to"] = 9_000_000_000;
        seal["next"] = 9_000_000_000;
        var changed = seal.ToJsonString(new(JsonSerializerDefaults.Web));
        using var key = ECDsa.Create(
            new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = Convert.FromBase64String(app.Settings["Audit:Seals:SigningKey"]!),
            }
        );
        var signature = Convert.ToBase64String(
            key.SignData(
                Encoding.UTF8.GetBytes(changed),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence
            )
        );
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_seals SET text = $t${changed}$t$, signature = '{signature}' WHERE run = {run}"
        );
    }
}
