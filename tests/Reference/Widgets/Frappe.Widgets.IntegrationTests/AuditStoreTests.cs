using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Frappe.Platform.Persistence.Migrations;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The store of the audit on a real PostgreSQL: who reaches what, how it ends, and what is left of a person. Nothing
/// writes to it yet but these tests.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "The SQL is written by the test itself."
)]
[NotInParallel(nameof(MigratorTests))]
public sealed class AuditStoreTests(WidgetsApp app)
{
    [Test]
    public async Task Tenant_ReadsItsOwnEntries_AndNeverTheAddress()
    {
        var (mine, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var id = await AddAsync(mine);
        await AddAsync(other);

        await Assert.That(await CountAsync(mine, "audit_entries")).IsEqualTo(1);
        await Assert.That(await CountAsync(mine, "audit_targets")).IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<string>(mine, "SELECT string_agg(part, ',') FROM platform.audit_origins")
            )
            .IsEqualTo("device");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"SELECT string_agg(part, ',' ORDER BY part) FROM platform.audit_origins WHERE entry_id = '{id}'"
                )
            )
            .IsEqualTo("address,device");
    }

    [Test]
    public async Task EntryOfNoTenant_IsWrittenByWorkOfNone_AndReadOnlyByTheAuditor()
    {
        var id = await AddAsync(tenant: null);

        await Assert.That(await CountAsync(tenant: null, "audit_entries")).IsEqualTo(0);
        await Assert.That(await CountAsync(await app.NewTenantAsync(), "audit_entries")).IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>($"SELECT count(*) FROM platform.audit_entries WHERE id = '{id}'")
            )
            .IsEqualTo(1);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Work_WritesInTheNameOfNoOtherTenant(bool ofNoTenant)
    {
        var (mine, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());

        var act = () => app.ScalarAsRuntimeAsync<long>(mine, Entry(Guid.CreateVersion7(), ofNoTenant ? null : other));

        await RefusedAsync(act);
    }

    [Test]
    [Arguments("UPDATE platform.audit_entries SET action = 'nothing' RETURNING 1::bigint")]
    [Arguments("DELETE FROM platform.audit_entries RETURNING 1::bigint")]
    [Arguments("DELETE FROM platform.audit_targets RETURNING 1::bigint")]
    [Arguments("DELETE FROM platform.audit_origins RETURNING 1::bigint")]
    [Arguments("SELECT count(*) FROM platform.audit_entries_activity_rest")]
    [Arguments("SELECT platform.audit_add_periods(1)::bigint")]
    [Arguments("SELECT platform.audit_drop_period('access', '2020-01-01')::int::bigint")]
    [Arguments("SELECT platform.audit_erase_actor('person', 'ana')")]
    [Arguments("SELECT 1::bigint FROM platform.audit_take_all()")]
    public async Task Application_NeitherChangesTheAudit_NorGoesAroundIt(string statement)
    {
        var tenant = await app.NewTenantAsync();

        await RefusedAsync(() => app.ScalarAsRuntimeAsync<long>(tenant, statement));
    }

    [Test]
    [Arguments("UPDATE platform.audit_entries SET action = 'nothing' RETURNING 1::bigint")]
    [Arguments("DELETE FROM platform.audit_entries RETURNING 1::bigint")]
    [Arguments(
        "INSERT INTO platform.audit_origins VALUES ('device', now(), gen_random_uuid(), NULL, 'x', 'x') RETURNING 1::bigint"
    )]
    [Arguments("SELECT count(*) FROM widgets.widgets")]
    [Arguments("SELECT count(*) FROM platform.idempotency_keys")]
    public async Task Auditor_ReadsTheAudit_AndNothingMore(string statement)
    {
        await RefusedAsync(() => app.ScalarAsAuditorAsync<long>(statement));
    }

    [Test]
    public async Task Periods_AreReadyThreeMonthsAhead_AndAskingAgainAddsNone()
    {
        // 6 parents of months or weeks, and what is written now goes to a period of its own.
        var tenant = await app.NewTenantAsync();
        await AddAsync(tenant);
        var spare = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}' AND tableoid::regclass::text LIKE '%rest'"
        );
        var months = await app.ScalarAsOwnerAsync<long>(
            "SELECT count(*) FROM pg_class WHERE relname ~ '^audit_entries_activity_[0-9]{6}$' AND relname >= 'audit_entries_activity_' || to_char(now() AT TIME ZONE 'UTC', 'YYYYMM')"
        );

        await Assert.That(spare).IsEqualTo(0);
        await Assert.That(months).IsGreaterThanOrEqualTo(4);
        await Assert.That(await app.ScalarAsAuditorAsync<int>("SELECT platform.audit_add_periods(3)")).IsEqualTo(0);
    }

    /// <summary>PostgreSQL lets everybody run a function that is new, and these run as the owner.</summary>
    [Test]
    public async Task MigratorThatStopsHalfWay_LeavesNobodyAFunctionOfTheOwner()
    {
        await app.ExecuteAsOwnerAsync(
            """
            DROP FUNCTION platform.audit_drop_period(text, date, text), platform.audit_erase_actor(text, text), platform.audit_take_all();
            DROP POLICY own_read ON platform.audit_entries;
            CREATE FUNCTION public.stop() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'stopped'; END; $$;
            CREATE EVENT TRIGGER stops ON ddl_command_start WHEN TAG IN ('CREATE POLICY') EXECUTE FUNCTION public.stop();
            """
        );
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            await Assert.That(act).Throws<PostgresException>();
            var open = await app.ScalarAsOwnerAsync<long>(
                $"""
                SELECT count(*) FROM pg_proc
                WHERE pronamespace = 'platform'::regnamespace AND proname LIKE 'audit%'
                  AND has_function_privilege('{FrappeApp.RuntimeRole}', oid, 'EXECUTE')
                """
            );
            await Assert.That(open).IsEqualTo(0);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP EVENT TRIGGER stops; DROP FUNCTION public.stop()");
            await app.MigrateAsync(FrappeApp.RuntimeRole);
        }
    }

    [Test]
    public async Task PeriodsAskedForTwiceAtOnce_AreMadeOnce()
    {
        const string ask = "SELECT platform.audit_add_periods(14)";
        await using var first = new NpgsqlConnection(app.OwnerConnectionString);
        await first.OpenAsync();
        await using var work = await first.BeginTransactionAsync();
        await using var make = new NpgsqlCommand(ask, first, work);
        var made = (int)(await make.ExecuteScalarAsync())!;

        // It saw that they were missing before the first one committed, and waits for the tables.
        var second = app.ScalarAsAuditorAsync<int>(ask);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM pg_stat_activity WHERE usename = '{FrappeApp.AuditorRole}' AND wait_event_type = 'Lock' AND query = '{ask}'"
                ) > 0,
            "the second one to wait"
        );
        await work.CommitAsync();

        await Assert.That(made).IsGreaterThan(0);
        await Assert.That(await second).IsEqualTo(0);
    }

    [Test]
    public async Task EntryOfNoPeriod_IsKept_AndItsPeriodIsNotForced()
    {
        // Far beyond what is ready: the platform never stops because a month is missing.
        var tenant = await app.NewTenantAsync();
        await AddAsync(tenant, "date_trunc('month', now()) + interval '5 months 3 days'");

        await app.ScalarAsAuditorAsync<int>("SELECT platform.audit_add_periods(6)");

        await Assert.That(await CountAsync(tenant, "audit_entries")).IsEqualTo(1);
        await app.MigrateAsync(FrappeApp.RuntimeRole);
    }

    [Test]
    public async Task PeriodThatIsOver_GoesAlone()
    {
        var tenant = await app.NewTenantAsync();
        await CreatePeriodsAsync(2024, 2);
        const string then = "timestamptz '2024-02-29 23:59:59+00'";
        await AddAsync(tenant, then, "activity");
        await AddAsync(tenant, then, "access");

        var dropped = await app.ScalarAsAuditorAsync<bool>("SELECT platform.audit_drop_period('access', '2024-02-01')");
        var device = await app.ScalarAsAuditorAsync<bool>("SELECT platform.audit_drop_period('device', '2024-02-01')");
        var again = await app.ScalarAsAuditorAsync<bool>("SELECT platform.audit_drop_period('access', '2024-02-01')");

        await Assert.That(dropped).IsTrue();
        await Assert.That(device).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<string>(
                    tenant,
                    "SELECT string_agg(stream, ',') FROM platform.audit_entries"
                )
            )
            .IsEqualTo("activity");
        await Assert.That(await CountAsync(tenant, "audit_targets")).IsEqualTo(1);
        await Assert.That(await CountAsync(tenant, "audit_origins")).IsEqualTo(0);
        await app.ScalarAsAuditorAsync<bool>("SELECT platform.audit_drop_period('activity', '2024-02-01')");
        await Assert.That(await CountAsync(tenant, "audit_entries")).IsEqualTo(0);
    }

    [Test]
    [Arguments("access", "date_trunc('month', now() AT TIME ZONE 'UTC')::date")]
    [Arguments("activity", "date_trunc('month', now() AT TIME ZONE 'UTC' - interval '20 days')::date")]
    [Arguments("address", "date_trunc('week', now() AT TIME ZONE 'UTC' - interval '20 days')::date")]
    [Arguments("everything", "date '2020-01-01'")]
    [Arguments("activity", "(to_char(now() AT TIME ZONE 'UTC', 'YYYY-MM') || '-01 BC')::date")]
    [Arguments("address", "(to_char(now() AT TIME ZONE 'UTC', 'YYYY-MM-DD') || ' BC')::date")]
    public async Task WhatIsYoung_IsDroppedByNobody(string branch, string starts)
    {
        var act = () => app.ScalarAsAuditorAsync<bool>($"SELECT platform.audit_drop_period('{branch}', {starts})");

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.RaiseException);
    }

    [Test]
    public async Task PersonWhoIsErased_LeavesWhatTheyDid_AndNothingOfThemselves()
    {
        var tenant = await app.NewTenantAsync();
        var (gone, stays) = ($"gone-{tenant}", $"stays-{tenant}");
        await AddAsync(tenant, actor: gone);
        await AddAsync(tenant, actor: stays);

        var emptied = await app.ScalarAsAuditorAsync<long>($"SELECT platform.audit_erase_actor('person', '{gone}')");

        await Assert.That(emptied).IsEqualTo(1);
        var left = await app.ScalarAsAuditorAsync<string>(
            $"SELECT concat_ws('|', action, actor_name, reason, actor_name_salt, reason_salt, actor_name_proof IS NOT NULL, reason_proof IS NOT NULL) FROM platform.audit_entries WHERE actor_id = '{gone}'"
        );
        await Assert.That(left).IsEqualTo("widgets.archive_widget|t|t");
        await Assert.That(await CountAsync(tenant, "audit_targets")).IsEqualTo(2);
        await Assert.That(await CountAsync(tenant, "audit_origins")).IsEqualTo(1);
        var other = await app.ScalarAsAuditorAsync<string>(
            $"SELECT actor_name FROM platform.audit_entries WHERE actor_id = '{stays}'"
        );
        await Assert.That(other).IsEqualTo("name");
    }

    [Test]
    [Arguments("GRANT UPDATE ON platform.audit_entries TO frappe_strangers", "audit_entries can be changed")]
    [Arguments("GRANT SELECT ON platform.audit_entries_access_rest TO frappe_strangers", "around the policies")]
    [Arguments("GRANT EXECUTE ON FUNCTION platform.audit_erase_actor(text, text) TO frappe_strangers", "can be run")]
    [Arguments("GRANT frappe_auditor TO frappe_strangers", "can act as")]
    [Arguments("GRANT UPDATE ON platform.audit_entries TO frappe_strangers", "audit_entries can be changed", false)]
    public async Task RightThatArrivesByAnotherRole_StopsTheMigrator(string grant, string said, bool inherits = true)
    {
        // A role that is not inherited is one SET ROLE away.
        await app.ExecuteAsOwnerAsync(
            $"CREATE ROLE frappe_strangers NOLOGIN; {grant}; GRANT frappe_strangers TO {FrappeApp.RuntimeRole} WITH INHERIT {inherits}, SET TRUE"
        );
        try
        {
            await StoppedAsync(said);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP OWNED BY frappe_strangers; DROP ROLE frappe_strangers");
        }
    }

    [Test]
    [Arguments(
        "CREATE POLICY one_more ON platform.audit_entries FOR SELECT USING (true)",
        "DROP POLICY one_more ON platform.audit_entries"
    )]
    [Arguments(
        "ALTER POLICY own_read ON platform.audit_origins USING (true)",
        "DROP POLICY own_read ON platform.audit_origins"
    )]
    public async Task PolicyChangedByHand_StopsTheMigrator(string change, string undo)
    {
        await app.ExecuteAsOwnerAsync(change);
        try
        {
            await StoppedAsync("are not exactly the audit's");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync(undo);
            await app.MigrateAsync(FrappeApp.RuntimeRole);
        }
    }

    [Test]
    [Arguments("SELECT platform.audit_add_periods(0)")]
    [Arguments("SELECT platform.audit_drop_period('access', '2020-01-01')")]
    public async Task Auditor_NeverRunsAnythingAsTheOwner(string call)
    {
        // A type of its own with the name of one the function uses, which runs a function of its own when it is read.
        await using var connection = new NpgsqlConnection(app.AuditorConnectionString);
        await connection.OpenAsync();
        await using var attack = new NpgsqlCommand(
            $"""
            CREATE FUNCTION pg_temp.seize(anything pg_catalog.date) RETURNS boolean LANGUAGE plpgsql AS
                $x$ BEGIN RAISE EXCEPTION 'ran as %', current_user; END; $x$;
            CREATE DOMAIN pg_temp.date AS pg_catalog.date CHECK (pg_temp.seize(VALUE));
            {call};
            """,
            connection
        );

        await attack.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task Entry_IsOfTheTransactionThatWritesIt()
    {
        var tenant = await app.NewTenantAsync();
        const string forged = """
            INSERT INTO platform.audit_entries
                (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, position)
            VALUES ('activity', now(), gen_random_uuid(), 'change', 'success', '{0}', 'a', gen_random_uuid(), 'person', {1})
            RETURNING 1::bigint
            """;

        await RefusedAsync(() =>
            app.ScalarAsRuntimeAsync<long>(
                tenant,
                string.Format(CultureInfo.InvariantCulture, forged, tenant, "'9000000000000000000'")
            )
        );
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    string.Format(CultureInfo.InvariantCulture, forged, tenant, "pg_current_xact_id()")
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Migrator_RunAgain_WaitsForNobodyWhoIsWriting()
    {
        var tenant = await app.NewTenantAsync();
        await using var writer = new NpgsqlConnection(app.RuntimeConnectionString);
        await writer.OpenAsync();
        await using var work = await writer.BeginTransactionAsync();
        await using var write = new NpgsqlCommand(
            $"SELECT set_config('app.tenant_id', '{tenant}', true); {Entry(Guid.CreateVersion7(), tenant)}",
            writer,
            work
        );
        await write.ExecuteNonQueryAsync();

        // Whoever writes never ends here, so any wait for them fails, however long it is. Other tests of this database hold a
        // lock for a moment, and those are waited for as in production.
        await app.MigrateAsync(FrappeApp.RuntimeRole);

        await Assert.That(work.Connection).IsNotNull();
    }

    [Test]
    public async Task PeriodsThatComeAndGo_CancelNobodysWork()
    {
        var tenant = await app.NewTenantAsync();
        foreach (var month in Enumerable.Range(1, 8))
            await CreatePeriodsAsync(2023, month);

        using var stop = new CancellationTokenSource();
        // What reads all day names the entries first, as whoever writes does. A query somebody types does as it likes.
        const string ordered =
            "SELECT count(*) FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON entry.id = target.entry_id";
        const string typed =
            "SELECT count(*) FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id";
        Task<int>[] writers =
        [
            .. Enumerable.Range(0, 12).Select(_ => WriteUntilAsync(tenant, stop.Token)),
            .. Enumerable.Range(0, 6).Select(_ => ReadUntilAsync(ordered, TimeSpan.Zero, stop.Token)),
            .. Enumerable.Range(0, 2).Select(_ => ReadUntilAsync(typed, TimeSpan.FromMilliseconds(150), stop.Token)),
        ];
        try
        {
            foreach (var month in Enumerable.Range(1, 8))
                await app.ScalarAsAuditorAsync<bool>(
                    $"SELECT platform.audit_drop_period('activity', '2023-{month:00}-01')"
                );

            await app.ScalarAsAuditorAsync<int>("SELECT platform.audit_add_periods(12)");
        }
        finally
        {
            await stop.CancelAsync();
        }

        await Assert.That((await Task.WhenAll(writers)).Sum()).IsGreaterThan(0);
    }

    [Test]
    public async Task PeriodOfWhatPointsToAnEntry_GoesAlsoWithoutTheOneOfTheEntries()
    {
        await app.ExecuteAsOwnerAsync(
            "BEGIN; SELECT platform.audit_take_all(); CREATE TABLE platform.audit_targets_access_202201 PARTITION OF platform.audit_targets_access FOR VALUES FROM ('2022-01-01 00:00+00') TO ('2022-02-01 00:00+00'); COMMIT;"
        );

        await app.ScalarAsAuditorAsync<bool>("SELECT platform.audit_drop_period('access', '2022-01-01')");

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<bool>("SELECT to_regclass('platform.audit_targets_access_202201') IS NULL")
            )
            .IsTrue();
    }

    [Test]
    public async Task MissingAuditor_StopsTheMigrator_AndIsNamed()
    {
        var act = async () =>
            await app.MigrateAsync(FrappeApp.RuntimeRole, services =>
                services.Configure<MigratorOptions>(options => options.AuditorRole = "frappe_nobody")
            );

        var exception = await Assert.That(act).Throws<PolicyCoverageException>();
        await Assert.That(exception!.Message).Contains("The auditor role 'frappe_nobody' does not exist");
    }

    private static string Entry(
        Guid id,
        TenantId? tenant,
        string at = "now()",
        string stream = "activity",
        string actor = "ana"
    )
    {
        var owner = tenant is { } known ? $"'{known}'" : "NULL";
        return $"""
            WITH entry AS (SELECT {at} AS at),
            added AS (
                INSERT INTO platform.audit_entries
                    (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type, actor_id,
                     actor_name, actor_name_salt, actor_name_proof, reason, reason_salt, reason_proof)
                SELECT '{stream}', at, '{id}', 'change', 'success', {owner}, 'widgets.archive_widget', '{id}', 'person',
                       '{actor}', 'name', 's', 'p', 'reason', 's', 'p' FROM entry
            ),
            touched AS (
                INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, tenant_id, type, id)
                SELECT '{stream}', at, '{id}', 0, {owner}, 'widgets.widget', '1' FROM entry
            ),
            came AS (
                INSERT INTO platform.audit_origins (part, occurred_at, entry_id, tenant_id, value, salt)
                SELECT part, at, '{id}', {owner}, 'value', 's' FROM entry, unnest(ARRAY['address', 'device']) AS part
            )
            SELECT 1::bigint
            """;
    }

    private static async Task RefusedAsync(Func<Task<long>> act)
    {
        var exception = await Assert.That(async () => await act()).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    private async Task StoppedAsync(string said)
    {
        var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

        var exception = await Assert.That(act).Throws<PolicyCoverageException>();
        await Assert.That(exception!.Message).Contains(said);
    }

    private async Task<Guid> AddAsync(
        TenantId? tenant,
        string at = "now()",
        string stream = "activity",
        string actor = "ana"
    )
    {
        var id = Guid.CreateVersion7();
        await app.ScalarAsRuntimeAsync<long>(tenant, Entry(id, tenant, at, stream, actor));
        return id;
    }

    private async Task<int> ReadUntilAsync(string query, TimeSpan pause, CancellationToken stop)
    {
        var read = 0;
        while (!stop.IsCancellationRequested)
        {
            await app.ScalarAsAuditorAsync<long>(query);
            read++;
#pragma warning disable RS0030 // The pause of somebody who types: it is no wait for anything.
            await Task.Delay(pause, CancellationToken.None);
#pragma warning restore RS0030
        }

        return read;
    }

    /// <summary>Writes entry by entry, as a unit of work does: first what happened, and then what it touched.</summary>
    private async Task<int> WriteUntilAsync(TenantId tenant, CancellationToken stop)
    {
        var written = 0;
        await using var connection = new NpgsqlConnection(app.RuntimeConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        while (!stop.IsCancellationRequested)
        {
            var id = Guid.CreateVersion7();
            await using var work = await connection.BeginTransactionAsync(CancellationToken.None);
            foreach (
                var sql in (string[])
                    [
                        $"SELECT set_config('app.tenant_id', '{tenant}', true)",
                        $"INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type) VALUES ('activity', now(), '{id}', 'change', 'success', '{tenant}', 'a', '{id}', 'person')",
                        $"INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, tenant_id, type, id) VALUES ('activity', now(), '{id}', 0, '{tenant}', 'a', '1')",
                    ]
            )
            {
                await using var command = new NpgsqlCommand(sql, connection, work);
                await command.ExecuteNonQueryAsync(CancellationToken.None);
            }

            await work.CommitAsync(CancellationToken.None);
            written++;
        }

        return written;
    }

    private Task<long> CountAsync(TenantId? tenant, string table) =>
        app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT count(*) FROM platform.{table}");

    /// <summary>A month long gone, which nothing makes any more.</summary>
    private Task CreatePeriodsAsync(int year, int month)
    {
        var starts = new DateOnly(year, month, 1);
        return app.ExecuteAsOwnerAsync(
            // Other tests are writing and reading: the tables are taken as the audit itself does.
            "BEGIN; SELECT platform.audit_take_all(); "
                + string.Join(
                    ' ',
                    (
                        (string[])
                            [
                                "audit_entries_activity",
                                "audit_entries_access",
                                "audit_targets_activity",
                                "audit_targets_access",
                                "audit_origins_device",
                            ]
                    ).Select(branch =>
                        $"CREATE TABLE platform.{branch}_{starts:yyyyMM} PARTITION OF platform.{branch} FOR VALUES FROM ('{starts:yyyy-MM-dd} 00:00+00') TO ('{starts.AddMonths(1):yyyy-MM-dd} 00:00+00');"
                    )
                )
                + " COMMIT;"
        );
    }
}
