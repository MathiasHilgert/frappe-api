using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Npgsql;

namespace Frappe.Audit.IntegrationTests.Retention;

/// <summary>What was kept for long enough goes by itself, and nothing else does.</summary>
[ClassDataSource<AuditJobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(AuditJobsApp.Key)]
public sealed class KeepPeriodsTests(AuditJobsApp app)
{
    private const string Job = "audit.keep_periods";

    [Test]
    public async Task MonthThatIsOver_IsWrittenDown_ThenGoes_AndIsToldOnce()
    {
        var tenant = await app.NewTenantAsync();
        await CreateMonthAsync(2024, 3);
        await WriteAsync(tenant, "2024-03-31 23:59:59+00");

        await RunAsync();
        var planned = await StateAsync("2024-03-01");
        var stillThere = await CountAsync(tenant);
        await RunAsync();
        var settled = await StateAsync("2024-03-01");
        await RunAsync();

        await Assert.That(planned).IsEqualTo("access:1:open,activity:1:open,device:1:open");
        await Assert.That(stillThere).IsEqualTo(2);
        await Assert.That(settled).IsEqualTo("access:1:gone,activity:1:gone,device:1:gone");
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
        await Assert.That(await StateAsync("2024-03-01")).IsEqualTo(settled);
        await Assert.That(await ToldAsync("2024-03-01")).IsEqualTo(3);
    }

    /// <summary>A year and a half ago the refusals are over, and the changes are not.</summary>
    [Test]
    public async Task EachKind_IsKeptItsOwnTime()
    {
        var tenant = await app.NewTenantAsync();
        var month = TimeProvider.System.GetUtcNow().AddMonths(-18);
        await CreateMonthAsync(month.Year, month.Month);
        await WriteAsync(tenant, $"{month:yyyy-MM}-15 12:00:00+00");

        await RunAsync();
        await RunAsync();

        var left = await app.ScalarAsAuditorAsync<string>(
            $"SELECT string_agg(stream, ',') FROM platform.audit_entries WHERE tenant_id = '{tenant}'"
        );
        await Assert.That(left).IsEqualTo("activity");
        await Assert.That(await StateAsync($"{month:yyyy-MM}-01")).IsEqualTo("access:1:gone,device:1:gone");
    }

    /// <summary>The period goes before the database knows it: whatever stops there, the next run still tells it.</summary>
    [Test]
    public async Task PeriodThatWentAndNobodySaidSo_IsToldByTheNextRun()
    {
        await CreateMonthAsync(2024, 5);
        await RunAsync();
        foreach (var branch in new[] { "activity", "access", "device" })
            await app.ScalarAsAuditorAsync<bool>($"SELECT platform.audit_drop_period('{branch}', '2024-05-01')");

        await RunAsync();

        await Assert.That(await StateAsync("2024-05-01")).IsEqualTo("access:0:gone,activity:0:gone,device:0:gone");
        await Assert.That(await ToldAsync("2024-05-01")).IsEqualTo(3);
    }

    [Test]
    public async Task WhatFittedInNoPeriod_GoesWhenItIsOver_AndNotBefore()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant, "2024-07-10 12:00:00+00");
        await WriteAsync(tenant, $"{TimeProvider.System.GetUtcNow().AddDays(-100):yyyy-MM-dd} 12:00:00+00");

        await RunAsync();
        var planned = await StateAsync("2024-07-01");
        var stillThere = await CountAsync(tenant);
        await RunAsync();

        // An hour to put a wrong setting right, as with any other.
        await Assert.That(planned).IsEqualTo("access:1:open,activity:1:open,device:1:open");
        await Assert.That(stillThere).IsEqualTo(4);
        await Assert.That(await StateAsync("2024-07-01")).IsEqualTo("access:1:gone,activity:1:gone,device:1:gone");

        await Assert.That(await CountAsync(tenant)).IsEqualTo(2);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"SELECT string_agg(part, ',') FROM platform.audit_origins WHERE tenant_id = '{tenant}'"
                )
            )
            .IsEqualTo("device");
    }

    /// <summary>
    /// The first of these is a Saturday of a week that began the year before. A host whose clock went back would say it, and
    /// nothing would ever end again.
    /// </summary>
    [Test]
    public async Task DayThatIsLongGone_StopsNothing()
    {
        var tenant = await app.NewTenantAsync();
        await WriteAsync(tenant, "2000-01-01 00:00:05+00");

        await RunAsync();
        await RunAsync();
        await RunAsync();

        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
        await Assert.That(await StateAsync("1999-12-27")).IsEqualTo("address:1:gone");
    }

    [Test]
    [Arguments("1999-06-01")]
    [Arguments("infinity")]
    [Arguments("-infinity")]
    public async Task MomentNoPeriodHolds_IsNotWritten_NeitherWithNoEntry(string at) =>
        await Assert
            .That(() =>
                app.ScalarAsRuntimeAsync<long>(
                    tenant: null,
                    $"INSERT INTO platform.audit_origins (part, occurred_at, entry_id, value, salt) VALUES ('address', '{at}', uuidv7(), 'k1:AAAA', '\\x00')"
                )
            )
            .Throws<PostgresException>();

    /// <summary>
    /// An entry that touched nothing was written with no room for its month. What came later has to be in the same place as
    /// what it touched, or the audit would never end again.
    /// </summary>
    [Test]
    public async Task MonthThatBeganWithNoRoom_EndsWhole()
    {
        var tenant = await app.NewTenantAsync();
        var month = TimeProvider.System.GetUtcNow().AddMonths(3);
        await app.ExecuteAsOwnerAsync(
            $"""
            DROP TABLE platform.audit_targets_access_{month:yyyyMM};
            ALTER TABLE platform.audit_entries_access DETACH PARTITION platform.audit_entries_access_{month:yyyyMM};
            DROP TABLE platform.audit_entries_access_{month:yyyyMM};
            INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type)
            VALUES ('access', '{month:yyyy-MM}-02', uuidv7(), 'denied', 'denied', '{tenant}', 'widgets.archive_widget', uuidv7(), 'system')
            """
        );

        await RunAsync();

        var made = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM pg_class WHERE relname IN ('audit_entries_access_{month:yyyyMM}', 'audit_targets_access_{month:yyyyMM}')"
        );
        await app.ExecuteAsOwnerAsync($"DELETE FROM platform.audit_entries WHERE tenant_id = '{tenant}'");
        await RunAsync();
        await Assert.That(made).IsEqualTo(0);
    }

    [Test]
    public async Task ThereIsRoomForTheMonthsToCome()
    {
        await app.ExecuteAsOwnerAsync(
            $"DROP TABLE platform.audit_origins_device_{TimeProvider.System.GetUtcNow().AddMonths(2):yyyyMM}"
        );

        await RunAsync();

        var months = await app.ScalarAsAuditorAsync<long>(
            "SELECT count(*) FROM pg_class WHERE relname ~ '^audit_origins_device_[0-9]+$' AND relname >= 'audit_origins_device_' || to_char(now() AT TIME ZONE 'UTC', 'YYYYMM')"
        );
        await Assert.That(months).IsEqualTo(4);
    }

    private async Task RunAsync() =>
        await Assert
            .That(await app.Launcher.RunAsync(Job, TimeProvider.System.GetUtcNow(), CancellationToken.None))
            .IsEqualTo(JobOutcome.Completed);

    private Task CreateMonthAsync(int year, int month)
    {
        var starts = new DateOnly(year, month, 1);
        string[] branches =
        [
            "audit_entries_activity",
            "audit_entries_access",
            "audit_targets_activity",
            "audit_targets_access",
            "audit_origins_device",
        ];
        return app.ExecuteAsOwnerAsync(
            string.Join(
                ' ',
                branches.Select(branch =>
                    $"CREATE TABLE platform.{branch}_{starts:yyyyMM} PARTITION OF platform.{branch} FOR VALUES FROM ('{starts:yyyy-MM-dd} 00:00+00') TO ('{starts.AddMonths(1):yyyy-MM-dd} 00:00+00');"
                )
            )
        );
    }

    /// <summary>A change and a refusal of a moment, and where the change was done from.</summary>
    private Task WriteAsync(TenantId tenant, string at) =>
        app.ExecuteAsOwnerAsync(
            $"""
            WITH entry AS (
              INSERT INTO platform.audit_entries (stream, occurred_at, id, kind, result, tenant_id, action, operation_id, actor_type)
              SELECT stream, '{at}', uuidv7(), 'change', 'success', '{tenant}', 'widgets.archive_widget', uuidv7(), 'system'
              FROM unnest(ARRAY['activity', 'access']) AS stream RETURNING stream, occurred_at, id
            ), target AS (
              INSERT INTO platform.audit_targets (stream, occurred_at, entry_id, ordinal, tenant_id, type, id)
              SELECT stream, occurred_at, id, 0, '{tenant}', 'widgets.widget', '1' FROM entry
            )
            INSERT INTO platform.audit_origins (part, occurred_at, entry_id, tenant_id, value, salt)
            SELECT part, occurred_at, id, '{tenant}', 'k1:AAAA', '\x00' FROM entry, unnest(ARRAY['address', 'device']) AS part WHERE stream = 'activity'
            """
        );

    private Task<long> CountAsync(TenantId tenant) =>
        app.ScalarAsAuditorAsync<long>($"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{tenant}'");

    private Task<string?> StateAsync(string starts) =>
        app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(concat_ws(':', kind, entries, CASE WHEN purged_at IS NULL THEN 'open' ELSE 'gone' END), ',' ORDER BY kind)
            FROM audit.purges WHERE starts = '{starts}'
            """
        );

    private Task<long> ToldAsync(string starts) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM audit.outbox_messages WHERE subject LIKE '%period.purged%' AND payload::text LIKE '%{starts}%'"
        );
}
