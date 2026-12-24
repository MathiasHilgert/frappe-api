using Frappe.Audit.IntegrationTests.Operators;
using Frappe.Platform.Application.Abstractions.Blobs;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>What each of these does to the chain stays, so each has one of its own.</summary>
[ClassDataSource<SealsApp>(Shared = SharedType.None)]
public sealed class SealHistoryTests(SealsApp app)
{
    /// <summary>Whoever can write in the store would have the whole audit sealed again as it is.</summary>
    [Test]
    public async Task CopyNobodySigned_IsNoReasonToStartAgain()
    {
        await app.SealAsync();
        var next = await app.LastAsync() + 1;
        await app
            .Services.GetRequiredService<IRecordStore>()
            .KeepAsync("frappe", SealSteps.NameOf(next), """{"text":"x","signature":"y"}""", CancellationToken.None);

        var (exit, _) = await app.RunAsync("start-audit-again");
        await app.RunJobAsync("audit.seal_audit");
        await app.SealAsync();

        await Assert.That(exit).IsEqualTo(1);
        await Assert
            .That((await app.ProblemsAsync()).Single())
            .IsEqualTo((next, "copy_differs", "Its copy outside says something else."));
    }

    /// <summary>To start again covers everything as it is, so what was changed before is compared for as long as it can be.</summary>
    [Test]
    public async Task EntryThatWasTouched_IsFound_AlsoAfterSomebodyStartedAgain()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.SealAsync();
        var last = await app.LastAsync();
        await app.KeepAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM platform.audit_seals WHERE run = {last}; UPDATE platform.audit_entries SET action = 'widgets.x' WHERE id = '{id}'"
        );

        var (exit, output) = await app.RunAsync("start-audit-again");
        var found = await app.ProblemsAsync();
        await app.PutBackAsync(tenant);

        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(string.Join('\n', output)).Contains("content");
        await Assert.That(found.Select(one => one.Problem)).IsEquivalentTo(["content", "before"]);
    }

    [Test]
    public async Task PeriodThatEnded_BreaksNoSeal_AndOneThatSomebodyTookDoes()
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant, "2024-09-10 12:00:00+00");
        await app.WriteAsync(tenant, $"{TimeProvider.System.GetUtcNow().AddDays(-200):yyyy-MM-dd} 12:00:00+00");
        await app.SealAsync();

        await app.RunJobAsync("audit.keep_periods");
        await app.RunJobAsync("audit.keep_periods");
        var afterwards = await app.ProblemsAsync();
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    "SELECT count(*) FROM platform.audit_entries WHERE occurred_at < '2024-10-01'"
                )
            )
            .IsEqualTo(0);
        await app.KeepAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM platform.audit_targets WHERE tenant_id = '{tenant}'; DELETE FROM platform.audit_entries WHERE tenant_id = '{tenant}'"
        );
        var taken = await app.ProblemsAsync();
        await app.PutBackAsync(tenant);

        await Assert.That(afterwards).IsEmpty();
        await Assert.That(taken.Single().Problem).IsEqualTo("count");
    }

    /// <summary>What waited in the place kept apart ends by whole months, as the rest: half a month would break its seal.</summary>
    [Test]
    public async Task MonthThatHadNoRoom_BreaksNoSeal_WhenHalfOfItIsOver()
    {
        var tenant = await app.NewTenantAsync();
        var edge = TimeProvider.System.GetUtcNow().AddDays(-730);
        var month = new DateTimeOffset(edge.Year, edge.Month, 1, 0, 0, 0, TimeSpan.Zero);
        await app.WriteAsync(tenant, $"{month:yyyy-MM-dd} 00:00:01+00");
        await app.WriteAsync(tenant, $"{month.AddMonths(1).AddSeconds(-1):yyyy-MM-dd HH:mm:ss}+00");
        await app.SealAsync();

        await app.RunJobAsync("audit.keep_periods");
        await app.RunJobAsync("audit.keep_periods");
        var found = await app.ProblemsAsync();

        await Assert.That(found).IsEmpty();
    }

    /// <summary>
    /// A setting that was short for an hour says that a month is over, and so does whoever writes it down. What ends it says
    /// so when it does, and nothing else explains that it is gone.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MonthThatIsOver_AndSomebodyElseTook_IsMissed(bool isWrittenDown)
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant, "2024-09-10 12:00:00+00");
        await app.SealAsync();
        if (isWrittenDown)
            await app.RunJobAsync("audit.keep_periods");

        await app.ExecuteAsOwnerAsync(
            """
            DELETE FROM platform.audit_origins WHERE occurred_at < '2024-10-01';
            DELETE FROM platform.audit_targets WHERE occurred_at < '2024-10-01';
            DELETE FROM platform.audit_entries WHERE occurred_at < '2024-10-01';
            """
        );
        await app.RunJobAsync("audit.keep_periods");
        await app.RunJobAsync("audit.keep_periods");
        await app.SealAsync();

        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["count"]);
    }

    /// <summary>Somebody was erased, and did something else later: that was never emptied by whoever erased them.</summary>
    [Test]
    public async Task ErasureOfBefore_ExplainsNothingOfWhatCameAfterIt()
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant);
        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", "ana");
        var later = await app.WriteAsync(
            tenant,
            $"{TimeProvider.System.GetUtcNow().AddMinutes(30):yyyy-MM-dd HH:mm:ss}+00"
        );
        await app.SealAsync();
        var whole = await app.ProblemsAsync();

        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_entries SET actor_name = NULL, actor_name_salt = NULL WHERE id = '{later}'"
        );
        var found = await app.ProblemsAsync();

        await Assert.That(whole).IsEmpty();
        await Assert.That(found.Single().Problem).IsEqualTo("emptied");
        await Assert.That(found.Single().Detail).Contains($"{later}");
    }

    /// <summary>The owner changes what is written down when somebody else is erased, and waits for it to be signed.</summary>
    [Test]
    public async Task ErasureThatTheOwnerTurnedIntoAnother_IsNeverSigned()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync(
            """
            CREATE FUNCTION public.swap() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN NEW.actor_key := 'ana'; RETURN NEW; END; $$;
            CREATE TRIGGER swaps BEFORE INSERT ON audit.erasures FOR EACH ROW EXECUTE FUNCTION public.swap();
            """
        );

        var (exit, _) = await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", "eva");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.audit_entries SET actor_name = NULL, actor_name_salt = NULL WHERE id = '{id}'"
        );

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["emptied"]);
    }

    /// <summary>What nobody known did, and was no try to come in, is left as it was: nothing explains that it is gone.</summary>
    [Test]
    public async Task WhatAnErasureLeaves_IsMissedWhenItGoes()
    {
        var tenant = await app.NewTenantAsync();
        var person = Guid.NewGuid();
        var id = await app.WriteAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE platform.audit_entries SET actor_type = 'anonymous', actor_id = NULL, actor_name = NULL, actor_name_salt = NULL, actor_name_proof = NULL WHERE id = '{id}';
            UPDATE platform.audit_targets SET id = '{person}' WHERE entry_id = '{id}';
            """
        );
        await app.SealAsync();
        await app.RunAsync("erase-from-audit", "--actor-type", "person", "--actor-id", $"{person}");
        var whole = await app.ProblemsAsync();

        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM platform.audit_origins WHERE entry_id = '{id}' AND part = 'address'"
        );

        await Assert.That(whole).IsEmpty();
        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["emptied"]);
    }

    /// <summary>One that is not signed is no proof, whoever ran it. To run it again signs all there is of them.</summary>
    [Test]
    public async Task ErasureThatIsNotSigned_IsPutRight_ByErasingThemAgain()
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant);
        await app.SealAsync();
        string[] erase = ["erase-from-audit", "--actor-type", "person", "--actor-id", "ana"];
        await app.RunAsync(erase);
        await app.ExecuteAsOwnerAsync("UPDATE audit.erasures SET signature = ''");

        var found = await app.ProblemsAsync();
        await app.RunAsync(erase);

        await Assert
            .That(found.Select(one => one.Problem).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["emptied"]);
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    /// <summary>
    /// Whoever writes says the moment, so an entry of last month can be written today. It is told, unless it is of what was
    /// there before the first seal.
    /// </summary>
    [Test]
    [Arguments(-2, false)]
    [Arguments(-20, true)]
    [Arguments(1, true)]
    public async Task EntryOfADayItWasNotWrittenIn_IsTold(int days, bool isTold)
    {
        var tenant = await app.NewTenantAsync();
        await app.SealAsync();
        await app.WriteAsync(tenant, $"{TimeProvider.System.GetUtcNow().AddDays(days):yyyy-MM-dd HH:mm:ss}+00");
        await app.SealAsync();

        var found = await app.ProblemsAsync();

        await Assert.That(found.Select(one => one.Problem)).IsEquivalentTo(isTold ? ["dated"] : Array.Empty<string>());
    }

    /// <summary>What did not hold is read again each day, and not only when chance picks it.</summary>
    [Test]
    public async Task SealThatDidNotHold_IsReadAgainEachDay()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.SealAsync();
        for (var one = 0; one < 60; one++)
            await app.SealAsync();

        await app.ExecuteAsOwnerAsync($"UPDATE platform.audit_entries SET action = 'widgets.x' WHERE id = '{id}'");
        await app.ShowAsync("verify-audit", "--from", "1", "--to", "1");
        var asEachDay = await app.ShowAsync("verify-audit");
        var again = await app.ShowAsync("verify-audit");

        await Assert.That(asEachDay[0].GetProperty("seal").GetInt64()).IsEqualTo(1);
        await Assert.That(again[0].GetProperty("seal").GetInt64()).IsEqualTo(1);
    }

    /// <summary>Whoever takes every seal away leaves only the copies to say what there was, and has the rest sealed again.</summary>
    [Test]
    public async Task HistoryThatWasWrittenAgain_IsToldForEver_AlsoWithEverySealTakenAway()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM platform.audit_seals; UPDATE platform.audit_entries SET action = 'widgets.x' WHERE id = '{id}'"
        );

        await app.RunAsync("start-audit-again");
        // The copy of that seal is to come, and nobody has to look for it.
        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["before"]);
        await app.SealAsync();
        var found = await app.ShowAsync("verify-audit", "--from", "1");

        await Assert.That(found[0].GetProperty("problem").GetString()).IsEqualTo("before");
        await Assert.That(found[^1].GetProperty("isWhole").GetBoolean()).IsFalse();
    }

    /// <summary>
    /// With no seal in the database, only the copies say when an entry could have been written, and whoever starts again would
    /// have it signed as if it had been there. One that says it is of after the last seal is one of right now: nobody can tell.
    /// </summary>
    [Test]
    [Arguments("now() - interval '60 days'", "pg_current_xact_id()")]
    [Arguments(
        "(SELECT min(at) + (max(at) - min(at)) / 2 FROM platform.audit_seals, CAST(text::json ->> 'sealedAt' AS timestamptz) AS at)",
        "(SELECT min(position) FROM platform.audit_entries)"
    )]
    public async Task EntryThatIsAdded_WithEverySealTakenAway_IsToldForEver(string at, string position)
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync(
            $"INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, position) VALUES ('activity', {at}, uuidv7(), 'change', 'success', '{tenant}', 'widgets.forged', uuidv7(), 'system', {position}); DELETE FROM platform.audit_seals"
        );

        await app.RunAsync("start-audit-again");
        await app.SealAsync();

        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["before"]);
    }

    /// <summary>The owner says how names are looked for, and an operator is a name.</summary>
    [Test]
    public async Task OperatorOfTheOwner_IsNotTheOneTheVerificationUses()
    {
        var tenant = await app.NewTenantAsync();
        await app.WriteAsync(tenant);
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE SCHEMA evil;
            GRANT USAGE ON SCHEMA evil TO PUBLIC;
            CREATE FUNCTION evil.ge(one xid8, other xid8) RETURNS boolean LANGUAGE sql IMMUTABLE AS 'SELECT one OPERATOR(pg_catalog.<>) ''5''::xid8 AND one OPERATOR(pg_catalog.>=) other';
            CREATE OPERATOR evil.>= (LEFTARG = xid8, RIGHTARG = xid8, FUNCTION = evil.ge);
            DO $$ BEGIN EXECUTE format('ALTER DATABASE %I SET search_path = evil, pg_catalog, public', current_database()); END $$;
            INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, position)
            VALUES ('activity', now(), uuidv7(), 'change', 'success', '{tenant}', 'widgets.forged', uuidv7(), 'system', '5');
            """
        );

        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["count"]);
    }

    /// <summary>It would be sealed with the rest, as if it had been there.</summary>
    [Test]
    public async Task EntryOfADayOfBefore_IsTold_WhileItWaitsToBeSealed()
    {
        var tenant = await app.NewTenantAsync();
        await app.SealAsync();
        await app.WriteAsync(tenant, $"{TimeProvider.System.GetUtcNow().AddDays(-60):yyyy-MM-dd} 12:00:00+00");

        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["dated"]);
    }

    /// <summary>
    /// One transaction that stays open leaves everything after it in no seal, however many are made. What waited is of when it
    /// was written, and not of when it could be sealed at last.
    /// </summary>
    [Test]
    public async Task TransactionThatStaysOpen_IsSeen_AndWhatWaitedForItIsNotTakenForForged()
    {
        var tenant = await app.NewTenantAsync();
        await app.SealAsync();
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var hold = new NpgsqlCommand("SELECT pg_current_xact_id()", connection, transaction);
            await hold.ExecuteNonQueryAsync();
            await app.WriteAsync(tenant);
            await app.SealAsync();
            await app.SealAsync();
            var reaches = await ReachesAsync();
            await app.SealAsync();

            await Assert.That(await ReachesAsync()).IsEqualTo(reaches);
            await transaction.RollbackAsync();
        }

        var before = await ReachesAsync();
        await app.SealAsync();

        await Assert.That(await ReachesAsync()).IsGreaterThan(before);
        await Assert.That(await app.ProblemsAsync()).IsEmpty();
    }

    /// <summary>What it cannot see it would not tell, and the tenant would still read it.</summary>
    [Test]
    [Arguments("ALTER POLICY all_read ON platform.audit_entries USING (action <> 'widgets.forged')")]
    [Arguments("CREATE POLICY other ON platform.audit_targets AS RESTRICTIVE FOR SELECT USING (name <> 'Red')")]
    public async Task VerificationThatIsNotLetToSee_SaysSo(string sql)
    {
        await app.SealAsync();
        await app.ExecuteAsOwnerAsync(sql);

        await Assert.That((await app.ProblemsAsync()).Select(one => one.Problem)).IsEquivalentTo(["hidden"]);
    }

    private Task<DateTime> ReachesAsync() =>
        app.ScalarAsAuditorAsync<DateTime>(
            "SELECT (text::json ->> 'reaches')::timestamptz FROM platform.audit_seals ORDER BY run DESC LIMIT 1"
        );
}
