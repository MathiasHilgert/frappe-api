using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Scheduling;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<JobsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class JobTests(JobsApp app)
{
    private const string ArchiveStale = "widgets.archive_stale_widgets";
    private const string Subject = "frappe.widgets._internal.job.archive_stale_widgets";

    private static readonly DateTimeOffset Tick = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task OneFailingTenant_DoesNotStopTheOthers_AndItsRunIsDeadLettered()
    {
        var healthy = new[] { await ArrangeAsync(), await ArrangeAsync(), await ArrangeAsync() };
        var broken = await ArrangeAsync();
        app.Gate.FailNext(broken.Tenant, times: 1000);

        var outcome = await app.Launcher.RunAsync(ArchiveStale, Tick, CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        foreach (var (tenant, widget) in healthy)
            await WaitForStatusAsync(tenant, widget, "archived");

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", broken.Tenant)).Count == 1,
            "the failing tenant's run is dead-lettered"
        );
        var letter = (await app.Broker.DeadLettersAsync("widgets", broken.Tenant))[0];
        await Assert.That(letter.Headers[DeadLetterHeaders.Deliveries]).IsEqualTo("6");
        await Assert.That(letter.Headers[DeadLetterHeaders.Subject]).IsEqualTo(Subject);
        await Assert.That(await StatusAsync(broken.Tenant, broken.Widget)).IsEqualTo("active");
    }

    [Test]
    public async Task TickThatRunsTwice_AsksEachActiveTenantOnce_AndNoInactiveOne()
    {
        var (tenant, widget) = await ArrangeAsync();
        var inactive = await app.NewTenantAsync(active: false);
        var tick = Tick.AddDays(1);

        await app.Launcher.RunAsync(ArchiveStale, tick, CancellationToken.None);
        var late = await app.NewTenantAsync();
        var again = await app.Launcher.RunAsync(ArchiveStale, tick, CancellationToken.None);

        // A tick that died half way is recovered: it asks whoever it had not reached and nobody twice.
        await Assert.That(again).IsEqualTo(JobOutcome.Completed);
        await Assert.That(await RunsAsync(late)).IsEqualTo(1);

        await WaitForStatusAsync(tenant, widget, "archived");
        await Assert.That(await RunsAsync(tenant)).IsEqualTo(1);
        await Assert.That(await RunsAsync(inactive)).IsEqualTo(0);

        await app.Launcher.RunAsync(ArchiveStale, tick.AddDays(1), CancellationToken.None);
        await Assert.That(await RunsAsync(tenant)).IsEqualTo(2);
    }

    [Test]
    public async Task TickThatFindsThePreviousOneRunning_Skips()
    {
        var tenant = await app.NewTenantAsync();
        var locks = app.Services.GetRequiredService<IJobLock>();
        var running = await locks.TryAcquireAsync(ArchiveStale, CancellationToken.None);

        var skipped = await app.Launcher.RunAsync(ArchiveStale, Tick.AddDays(10), CancellationToken.None);
        var other = await app.Launcher.RunAsync("widgets.record_heartbeat", Tick, CancellationToken.None);

        await Assert.That(skipped).IsEqualTo(JobOutcome.Skipped);
        await Assert.That(await RunsAsync(tenant)).IsEqualTo(0);
        await Assert.That(other).IsEqualTo(JobOutcome.Completed);

        await running!.DisposeAsync();
        var next = await app.Launcher.RunAsync(ArchiveStale, Tick.AddDays(11), CancellationToken.None);
        await Assert.That(next).IsEqualTo(JobOutcome.Completed);
        await Assert.That(await RunsAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task Run_IsTheSystem_WithTheTickAsItsCause()
    {
        var (tenant, widget) = await ArrangeAsync();

        await app.Launcher.RunAsync(ArchiveStale, Tick.AddDays(20), CancellationToken.None);

        await WaitForStatusAsync(tenant, widget, "archived");
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<string>(
                    tenant,
                    $"SELECT modified_by FROM widgets.widgets WHERE id = '{widget.Value}'"
                )
            )
            .StartsWith("system");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{Subject}' AND causation_id IS NOT NULL"
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task GlobalJobThatReadsBusinessData_FindsNone()
    {
        await ArrangeAsync();

        var outcome = await app.Launcher.RunAsync(CountEveryWidgetJob.Name, Tick, CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(CountEveryWidgetJob.Seen).IsEqualTo(0);
    }

    private async Task<(TenantId Tenant, WidgetId Widget)> ArrangeAsync()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.widgets SET modified_at = '2020-01-01' WHERE id = '{widget.Value}'"
        );
        return (tenant, widget);
    }

    private Task WaitForStatusAsync(TenantId tenant, WidgetId widget, string status) =>
        FrappeApp.WaitUntilAsync(
            async () => string.Equals(await StatusAsync(tenant, widget), status, StringComparison.Ordinal),
            $"the widget is {status}"
        );

    private Task<string?> StatusAsync(TenantId tenant, WidgetId widget) =>
        app.ScalarAsRuntimeAsync<string>(tenant, $"SELECT status FROM widgets.widgets WHERE id = '{widget.Value}'");

    private async Task<long> RunsAsync(TenantId tenant) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{Subject}'"
        );
}
