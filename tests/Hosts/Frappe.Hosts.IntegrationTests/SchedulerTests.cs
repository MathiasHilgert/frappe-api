using Frappe.Jobs;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// The real clock over the real job store. Every Jobs host of the session shares that store, so a tick can land on
/// any of them: these tests run alone.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(Order = 1)]
public sealed class SchedulerTests(HostsApp app)
{
    [Test]
    public async Task TwoHosts_FireEachTickOnce_AndAJobThatNoLongerExistsLosesItsSchedule()
    {
        ClockJob.Ticks.Clear();
        await using (var first = Host())
        await using (var second = Host())
        {
            using var one = first.CreateClient();
            using var two = second.CreateClient();
            await FrappeApp.WaitUntilAsync(() => Task.FromResult(ClockJob.Ticks.Count >= 5), "the clock ticks");

            // Two nodes with one name would each take the other's running work for its own, left by a crash.
            await Assert
                .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM platform.qrtz_scheduler_state"))
                .IsEqualTo(2);
        }

        var ticks = ClockJob.Ticks.ToArray();
        await Assert.That(ticks.Distinct().Count()).IsEqualTo(ticks.Length);
        await Assert.That(ticks.All(tick => tick.Millisecond == 0 && tick.Offset == TimeSpan.Zero)).IsTrue();
        await Assert.That(await ScheduledAsync(ClockJob.Name)).IsEqualTo(1);

        await using var next = new HostFactory<JobsHost>(app);
        using var client = next.CreateClient();

        await Assert.That(await ScheduledAsync(ClockJob.Name)).IsEqualTo(0);
        await Assert.That(await ScheduledAsync("widgets.archive_stale_widgets")).IsEqualTo(1);
        await Assert.That(await ScheduledAsync("platform.purge_outbox")).IsEqualTo(1);
    }

    [Test]
    public async Task RestartedHost_LeavesAnUnchangedScheduleAlone_AndStoresAChangedOne()
    {
        const string nextFire =
            "SELECT next_fire_time FROM platform.qrtz_triggers WHERE trigger_name = 'widgets.archive_stale_widgets'";
        const string cron =
            "SELECT cron_expression FROM platform.qrtz_cron_triggers WHERE trigger_name = 'widgets.archive_stale_widgets'";
        await using (var first = new HostFactory<JobsHost>(app))
            first.CreateClient().Dispose();

        // A moment the schedule itself would never compute, so that storing the trigger again would be seen.
        await app.ExecuteAsOwnerAsync(
            "UPDATE platform.qrtz_triggers SET next_fire_time = next_fire_time + 10000000 WHERE trigger_name = 'widgets.archive_stale_widgets'"
        );
        var before = await app.ScalarAsOwnerAsync<long>(nextFire);
        await app.ExecuteAsOwnerAsync(
            "UPDATE platform.qrtz_cron_triggers SET cron_expression = '0 0 4 * * ?' WHERE trigger_name = 'platform.purge_outbox'"
        );
        await using (var second = new HostFactory<JobsHost>(app))
            second.CreateClient().Dispose();

        await Assert.That(await app.ScalarAsOwnerAsync<long>(nextFire)).IsEqualTo(before);
        await Assert.That(await app.ScalarAsOwnerAsync<string>(cron)).IsEqualTo("0 0 3 * * ?");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM platform.qrtz_job_details WHERE NOT requests_recovery"
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    "SELECT cron_expression FROM platform.qrtz_cron_triggers WHERE trigger_name = 'platform.purge_outbox'"
                )
            )
            .IsEqualTo("0 */10 * * * ?");
    }

    [Test]
    public async Task Jobs_WithoutItsDirectConnection_RefusesToStart_AndNamesIt()
    {
        Dictionary<string, string?> without = new(StringComparer.Ordinal)
        {
            ["Scheduler:ConnectionString"] = string.Empty,
        };
        await using var host = new HostFactory<JobsHost>(app, overrides: without);

        var failure = await Assert.That(() => host.CreateClient()).Throws<Exception>();

        await Assert.That(failure!.Message).Contains("Scheduler:ConnectionString");
    }

    private HostFactory<JobsHost> Host() => new(app, configure: services => services.AddPlatformJob<ClockJob>());

    private async Task<long> ScheduledAsync(string job) =>
        await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM platform.qrtz_triggers WHERE trigger_name = '{job}'");
}
