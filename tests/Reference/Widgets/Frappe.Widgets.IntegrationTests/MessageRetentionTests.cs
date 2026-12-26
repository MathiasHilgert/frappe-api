using Frappe.Platform.Messaging;
using Frappe.Widgets.Application.Ledger.InspectWidget;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What NATS forgets, and what it never does.</summary>
[ClassDataSource<ShortMemoryApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(MessageRetentionTests))]
public sealed class MessageRetentionTests(ShortMemoryApp app)
{
    [Test]
    public async Task HandledMessage_AndDeadLetter_AreForgotten()
    {
        var tenant = await app.NewTenantAsync();
        await app.WidgetsClientFor(tenant).AssembleAsync();

        // Nobody assembled this widget, so its inspection is given up on.
        await ScheduleAsync(tenant, Guid.CreateVersion7(), TimeProvider.System.GetUtcNow());
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the message is given up on"
        );

        await FrappeApp.WaitUntilAsync(
            async () => await app.Broker.KeptAsync("widgets") == 0,
            "the stream forgets what it delivered"
        );
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 0,
            "the dead letter is forgotten"
        );
    }

    [Test]
    public async Task ScheduledMessage_WaitsLongerThanTheStreamRemembers_AndArrivesOnce()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();

        await ScheduleAsync(tenant, widget.Value, TimeProvider.System.GetUtcNow() + (ShortMemoryApp.Retention * 2));

        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, widget.Value)).Contains("inspected", StringComparer.Ordinal),
            "the scheduled message arrives"
        );
        await Assert
            .That((await app.LedgerAsync(tenant, widget.Value)).Count(kind => kind is "inspected"))
            .IsEqualTo(1);

        // Once delivered it is a message like any other.
        await FrappeApp.WaitUntilAsync(
            async () => await app.Broker.KeptAsync("widgets") == 0,
            "the stream forgets what it delivered"
        );
    }

    [Test]
    public async Task ConsumerThatStops_IsSeenFallingBehind_UntilItReadsAgain()
    {
        const string consumer = "widgets-WidgetInspectionRequestedSubscriber";
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        using MetricRecorder recorder = new("frappe.platform.consumer.oldest_age", everywhere: true);
        double Age() =>
            recorder
                .Measurements.LastOrDefault(one =>
                    string.Equals(one.Labels["frappe.messaging.consumer"], consumer, StringComparison.Ordinal)
                )
                ?.Value
            ?? 0;

        await app.Broker.PauseAsync("widgets", consumer);
        try
        {
            await ScheduleAsync(tenant, widget.Value, TimeProvider.System.GetUtcNow());
            await FrappeApp.WaitUntilAsync(() => Task.FromResult(Age() > 0.5), "the age of what it owes is measured");
        }
        finally
        {
            await app.Broker.ResumeAsync("widgets", consumer);
        }

        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, widget.Value)).Contains("inspected", StringComparer.Ordinal),
            "it reads what it owed"
        );
    }

    [Test]
    public async Task MessageTheStreamForgot_BeforeItWasGivenUpOn_LeavesNoEmptyDeadLetter()
    {
        // The name of a dead-letter stream, less what the names of all streams start with.
        const string deadLetters = "dlq_widgets";
        var tenant = await app.NewTenantAsync();
        await FrappeApp.WaitUntilAsync(
            async () => await app.Broker.KeptAsync(deadLetters) == 0,
            "the dead letters of other tests are forgotten"
        );

        await app.Broker.GiveUpOnAsync("widgets", "widgets-WidgetInspectionRequestedSubscriber", sequence: 1_000_000);
        await ScheduleAsync(tenant, Guid.CreateVersion7(), TimeProvider.System.GetUtcNow());

        // Advisories are read in order: once the second one is a dead letter, the first was handled.
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the message that does exist is given up on"
        );
        await Assert.That(await app.Broker.KeptAsync(deadLetters)).IsEqualTo(1);
    }

    private async Task ScheduleAsync(TenantId tenant, Guid widget, DateTimeOffset due) =>
        await app.WidgetsClientFor(tenant)
            .ChangeAsync(
                (services, _) =>
                {
                    services
                        .GetRequiredService<IMessageScheduler>()
                        .Schedule(new WidgetInspectionRequested(widget), due);
                    return ValueTask.FromResult(Result.Success);
                }
            );
}
