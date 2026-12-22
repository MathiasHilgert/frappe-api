using Frappe.Platform.Persistence.Migrations;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The store of the audit on a real PostgreSQL: who reaches what, how it ends, and what is left of a person. Nothing
/// writes to it yet but these tests.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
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
    public async Task RightThatArrivesByAnotherRole_StopsTheMigrator(string grant, string said)
    {
        await app.ExecuteAsOwnerAsync(
            $"CREATE ROLE frappe_strangers NOLOGIN; {grant}; GRANT frappe_strangers TO {FrappeApp.RuntimeRole}"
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

    private Task<long> CountAsync(TenantId? tenant, string table) =>
        app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT count(*) FROM platform.{table}");

    /// <summary>A month long gone, which nothing makes any more.</summary>
    private Task CreatePeriodsAsync(int year, int month)
    {
        var starts = new DateOnly(year, month, 1);
        return app.ExecuteAsOwnerAsync(
            string.Join(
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
        );
    }
}
