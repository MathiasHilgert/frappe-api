using System.Text.Json;
using Frappe.Audit.IntegrationTests.Entries;
using Frappe.Audit.IntegrationTests.Operators;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>
/// Whoever has the whole database can change the audit, and cannot do it unseen. Each test undoes what it changed: the chain
/// is of all of them.
/// </summary>
[ClassDataSource<SealsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(SealsApp.Key)]
public sealed class SealTests(SealsApp app)
{
    public static IEnumerable<(string Touch, string Problem)> SealsTouched() =>
        [
            (
                "UPDATE platform.audit_seals SET text = replace(text, '\"parts\":', '\"parts\": ') WHERE run = {0}",
                "signature"
            ),
            ("DELETE FROM platform.audit_seals WHERE run = {0}", "missing,chain"),
            ("DELETE FROM platform.audit_seals WHERE run > {0}", "copy_ahead"),
        ];

    public static IEnumerable<(string Touch, string Problem)> EntriesTouched() =>
        [
            ("UPDATE platform.audit_entries SET action = 'widgets.assemble' WHERE id = '{0}'", "content"),
            ("UPDATE platform.audit_entries SET actor_id = 'eva' WHERE id = '{0}'", "content"),
            (
                "DELETE FROM platform.audit_targets WHERE entry_id = '{0}'; UPDATE platform.audit_entries SET occurred_at = occurred_at + interval '1 microsecond' WHERE id = '{0}'",
                "content,emptied"
            ),
            ("UPDATE platform.audit_targets SET fields = '[]' WHERE entry_id = '{0}'", "content"),
            ("UPDATE platform.audit_targets SET name = 'Red' WHERE entry_id = '{0}'", "content"),
            ("DELETE FROM platform.audit_targets WHERE entry_id = '{0}'", "content"),
            ("UPDATE platform.audit_targets SET content_proof = NULL WHERE entry_id = '{0}'", "content"),
            ("UPDATE platform.audit_targets SET content_salt = '\\x01' WHERE entry_id = '{0}'", "content"),
            (
                "UPDATE platform.audit_targets SET name = NULL, fields = NULL, content_salt = NULL WHERE entry_id = '{0}'",
                "emptied"
            ),
            (
                "DELETE FROM platform.audit_targets WHERE entry_id = '{0}'; DELETE FROM platform.audit_entries WHERE id = '{0}'",
                "count"
            ),
            (
                "INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, action, operation_id, actor_type, position) SELECT stream, occurred_at, uuidv7(), kind, result, action, operation_id, 'system', position FROM platform.audit_entries WHERE id = '{0}'",
                "count"
            ),
            (
                "UPDATE platform.audit_entries SET actor_name = (SELECT actor_name FROM platform.audit_entries WHERE id = '{1}') WHERE id = '{0}'",
                "unreadable"
            ),
            ("UPDATE platform.audit_entries SET actor_name_salt = '\\x01' WHERE id = '{0}'", "personal"),
            ("UPDATE platform.audit_entries SET actor_name = NULL, actor_name_salt = NULL WHERE id = '{0}'", "emptied"),
            ("DELETE FROM platform.audit_origins WHERE entry_id = '{0}' AND part = 'address'", "emptied"),
            (
                "UPDATE platform.audit_origins SET tenant_id = NULL WHERE entry_id = '{0}' AND part = 'device'",
                "content"
            ),
            // Another one with its id, which the key of the table allows.
            (
                "INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, action, operation_id, actor_type, actor_id, position) SELECT stream, occurred_at + interval '1 minute', id, kind, result, action, operation_id, 'system', 'framed', position FROM platform.audit_entries WHERE id = '{0}'",
                "count"
            ),
            // Where no seal will ever reach.
            (
                "INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, action, operation_id, actor_type, position) SELECT stream, occurred_at, uuidv7(), kind, result, action, operation_id, 'system', '9000000000000000000' FROM platform.audit_entries WHERE id = '{0}'",
                "unsealed"
            ),
            // The month is written down as ended by whoever may write it down, and one of its entries is taken.
            (
                "INSERT INTO audit.purges (id, kind, starts, entries, planned_at, purged_at, created_at, created_by, modified_at, modified_by, version) VALUES (uuidv7(), 'Activity', date_trunc('month', now())::date, 1, now(), now(), now(), 'x', now(), 'x', 1); DELETE FROM platform.audit_targets WHERE entry_id = '{0}'; DELETE FROM platform.audit_entries WHERE id = '{0}'",
                "count"
            ),
            // The same where what ends a month signs it, with something the key did sign.
            (
                "INSERT INTO platform.audit_ended SELECT 'activity', date_trunc('month', now())::date, signature FROM platform.audit_seals LIMIT 1; DELETE FROM platform.audit_targets WHERE entry_id = '{0}'; DELETE FROM platform.audit_entries WHERE id = '{0}'",
                "count"
            ),
            ("UPDATE platform.audit_origins SET salt = '\\x01' WHERE entry_id = '{0}' AND part = 'device'", "personal"),
        ];

    [Test]
    public async Task HourInWhichNothingHappened_IsSealedToo_AndCopiedOutside()
    {
        await app.SealAsync();
        var before = await app.LastAsync();

        await app.SealAsync();

        await Assert.That(await app.LastAsync()).IsEqualTo(before + 1);
        await Assert.That(await CopyAsync(before + 1)).IsEqualTo(await SealedAsync(before + 1));
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(EntriesTouched))]
    public async Task EntryThatWasTouched_IsFound_AndSaysWhatItWas(string touch, string problem)
    {
        var tenant = await app.NewTenantAsync();
        var (first, second) = (await app.WriteAsync(tenant), await app.WriteAsync(tenant));
        await app.SealAsync();
        await app.KeepAsync(tenant);

        await app.ExecuteAsOwnerAsync(string.Format(null, touch, first, second));
        var found = await app.ProblemsAsync();
        await app.PutBackAsync(tenant);

        await Assert
            .That(found.Select(one => one.Problem).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(problem.Split(','));
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(SealsTouched))]
    public async Task SealThatWasTouched_IsFound(string touch, string problems)
    {
        await app.SealAsync();
        var run = await app.LastAsync();
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync("CREATE TABLE public.seals AS SELECT * FROM platform.audit_seals");

        await app.ExecuteAsOwnerAsync(string.Format(null, touch, run));
        var found = await app.ProblemsAsync();
        await app.ExecuteAsOwnerAsync(
            "DELETE FROM platform.audit_seals; INSERT INTO platform.audit_seals SELECT * FROM public.seals; DROP TABLE public.seals"
        );

        await Assert.That(string.Join(',', found.Select(one => one.Problem))).IsEqualTo(problems);
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    /// <summary>Whoever takes the last seals away could write that hour again, and have it sealed as if it were new.</summary>
    [Test]
    public async Task DatabaseThatLostItsLastSeals_IsNotSealedAgain_UntilSomebodySaysWhy()
    {
        await app.SealAsync();
        await app.SealAsync();
        var last = await app.LastAsync();
        await app.ExecuteAsOwnerAsync($"DELETE FROM platform.audit_seals WHERE run = {last}");

        var refused = await app.RunJobAsync("audit.seal_audit");
        var (exit, _) = await app.RunAsync("start-audit-again");

        await Assert.That(refused).IsEqualTo(JobOutcome.Failed);
        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(await app.LastAsync()).IsEqualTo(last + 1);
        await app.SealAsync();
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    /// <summary>A long transaction says when it wrote and not when it commits: a clock would leave it out of every seal.</summary>
    [Test]
    public async Task EntryThatCommitsLate_IsInTheNextSeal()
    {
        var tenant = await app.NewTenantAsync();
        await app.SealAsync();
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var id = Guid.CreateVersion7();
        await using (
            var insert = new NpgsqlCommand(
                "INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type) VALUES ('activity', now(), $1, 'change', 'success', $2, 'widgets.late', $1, 'system')",
                connection,
                transaction
            )
        )
        {
            insert.Parameters.Add(new() { Value = id });
            insert.Parameters.Add(new() { Value = tenant.Value });
            await insert.ExecuteNonQueryAsync();
        }

        await app.SealAsync();
        var without = await SealedAsync(await app.LastAsync());
        await transaction.CommitAsync();
        await app.SealAsync();
        var with = await SealedAsync(await app.LastAsync());

        await Assert.That(EntriesOf(without)).IsEqualTo(0);
        await Assert.That(EntriesOf(with)).IsGreaterThanOrEqualTo(1);
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    public async Task PersonWhoIsErased_BreaksNoSeal()
    {
        var tenant = await app.NewTenantAsync();
        var subject = $"user-{Guid.NewGuid():N}";
        using var gone = Reader.Of(app, tenant, Reader.Everything, subject);
        await gone.AssembleAsync();
        await app.SealAsync();

        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", subject);

        await Assert.That(await app.ProblemsAsync()).IsEmpty();
        // Whoever verifies is told whose data was missing for that.
        var verdict = (await app.ShowAsync("verify-audit", "--from", "1"))[^1];
        await Assert
            .That(verdict.GetProperty("erased").EnumerateArray().Select(one => one.GetProperty("id").GetString()))
            .Contains(subject);
    }

    /// <summary>The application may write there. The signature is of another erasure, which somebody did run.</summary>
    [Test]
    public async Task ErasureNobodyRan_ExplainsNothing()
    {
        var tenant = await app.NewTenantAsync();
        var (subject, other) = ($"user-{Guid.NewGuid():N}", $"user-{Guid.NewGuid():N}");
        using var ana = Reader.Of(app, tenant, Reader.Everything, subject);
        await ana.AssembleAsync();
        await app.SealAsync();
        await app.KeepAsync(tenant);
        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", other);

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO audit.erasures (id, actor_kind, actor_key, signature, started_at, entries, erased_at, created_at, created_by, modified_at, modified_by, version)
            SELECT uuidv7(), actor_kind, '{subject}', signature, started_at, 1, erased_at, created_at, created_by, modified_at, modified_by, version FROM audit.erasures WHERE actor_key = '{other}';
            UPDATE platform.audit_entries SET actor_name = NULL, actor_name_salt = NULL WHERE actor_id = '{subject}';
            """
        );
        var found = await app.ProblemsAsync();
        await app.PutBackAsync(tenant);

        await Assert.That(found.Select(one => one.Problem)).IsEquivalentTo(["emptied"]);
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    public async Task SealThatIsNotYet_IsRefused_AndNotSaidToBeWhole()
    {
        await app.SealAsync();

        var (exit, lines) = await app.RunAsync("verify-audit", "--from", $"{await app.LastAsync() + 1}");

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(lines).IsEmpty();
    }

    /// <summary>
    /// What the last seal says goes on in the next one. Whoever changes it, waits for that, and puts it back, would have what
    /// they wrote signed.
    /// </summary>
    [Test]
    public async Task SealThatWasTouched_IsNeverGoneOnFrom()
    {
        await app.SealAsync();
        var last = await app.LastAsync();
        await app.ExecuteAsOwnerAsync("CREATE TABLE public.seals AS SELECT * FROM platform.audit_seals");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_seals SET text = replace(text, '\"database\":\"', '\"database\":\"9') WHERE run = {last}"
        );

        var refused = await app.RunJobAsync("audit.seal_audit");
        await app.ExecuteAsOwnerAsync(
            "DELETE FROM platform.audit_seals; INSERT INTO platform.audit_seals SELECT * FROM public.seals; DROP TABLE public.seals"
        );

        await Assert.That(refused).IsEqualTo(JobOutcome.Failed);
        await Assert.That(await app.LastAsync()).IsEqualTo(last);
    }

    /// <summary>One moment no clock can hold would stop the sealing for ever, and only the owner could take it away.</summary>
    [Test]
    [Arguments("20000-01-01")]
    [Arguments("infinity")]
    public async Task EntryOfAMomentNobodyCanRead_IsNotWritten(string at)
    {
        var tenant = await app.NewTenantAsync();

        await Assert
            .That(() =>
                app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    $"INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type) VALUES ('activity', '{at}', uuidv7(), 'change', 'success', '{tenant}', 'widgets.late', uuidv7(), 'system')"
                )
            )
            .Throws<PostgresException>();
    }

    /// <summary>The seal is committed first. Whatever stops before its copy, the next run brings it.</summary>
    [Test]
    public async Task SealThatWasNotCopied_IsTold_AndCopiedByTheNextRun()
    {
        await app.SealAsync();
        var run = await app.LastAsync() + 1;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var added = await scope.ServiceProvider.GetRequiredService<IAuditSeals>().SealAsync(CancellationToken.None);
            await Assert.That(added.IsSuccess).IsTrue();
        }

        var told = await app.ProblemsAsync();
        await app.SealAsync();

        await Assert.That(told.Select(one => one.Problem)).IsEquivalentTo(["copy_missing"]);
        await Assert.That(await CopyAsync(run)).IsEqualTo(await SealedAsync(run));
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    [Test]
    public async Task WhatIsBroken_IsToldToWhoeverRunsThePlatform()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.KeepAsync(tenant);
        await app.ExecuteAsOwnerAsync($"UPDATE platform.audit_entries SET action = 'widgets.x' WHERE id = '{id}'");

        var outcome = await app.RunJobAsync("audit.verify_audit");
        await app.PutBackAsync(tenant);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    "SELECT payload::text FROM audit.outbox_messages WHERE subject LIKE '%seal.broken%' ORDER BY id DESC LIMIT 1"
                )
            )
            .Contains("content");
    }

    [Test]
    [Arguments("SELECT count(*) FROM platform.audit_seals")]
    [Arguments("INSERT INTO platform.audit_seals VALUES (1000000, '', '')")]
    [Arguments("SELECT count(*) FROM platform.audit_ended")]
    [Arguments("INSERT INTO platform.audit_ended VALUES ('access', '2020-01-01', '')")]
    public async Task Application_HasNoRightOnTheSeals(string sql) =>
        await Assert.That(() => app.ScalarAsRuntimeAsync<long>(tenant: null, sql)).Throws<PostgresException>();

    [Test]
    [Arguments("UPDATE platform.audit_seals SET signature = ''")]
    [Arguments("DELETE FROM platform.audit_seals")]
    [Arguments("INSERT INTO platform.audit_ended VALUES ('access', '2020-01-01', '')")]
    public async Task Auditor_ChangesNoSeal(string sql) =>
        await Assert.That(() => app.ScalarAsAuditorAsync<long>(sql)).Throws<PostgresException>();

    [Test]
    public async Task StartingAgain_IsRefused_WhenNothingWentBack()
    {
        await app.SealAsync();

        await Assert.That((await app.RunAsync("start-audit-again")).Exit).IsEqualTo(1);
    }

    private static long EntriesOf(string seal) =>
        JsonElement
            .Parse(JsonElement.Parse(seal).GetProperty("text").GetString()!)
            .GetProperty("parts")
            .EnumerateArray()
            .Sum(part => part.GetProperty("entries").GetInt64());

    /// <summary>A seal as its copy is written.</summary>
    private async Task<string> SealedAsync(long run) =>
        (
            await app.ScalarAsAuditorAsync<string>(
                $"SELECT json_build_object('text', text, 'signature', signature)::text FROM platform.audit_seals WHERE run = {run}"
            )
        )!;

    private async Task<string?> CopyAsync(long run)
    {
        var copy = await app
            .Services.GetRequiredService<IRecordStore>()
            .ReadAsync("frappe", SealSteps.NameOf(run), CancellationToken.None);
        if (copy is null)
            return null;

        return await app.ScalarAsOwnerAsync<string>(
            $"SELECT json_build_object('text', c ->> 'text', 'signature', c ->> 'signature')::text FROM (SELECT $j${copy}$j$::json) AS one (c)"
        );
    }
}
