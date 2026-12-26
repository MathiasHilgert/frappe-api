using System.Net;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Nats;
using Frappe.Widgets.Application.Calibrations.RequestCalibration;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The saga and the external effect, over real PostgreSQL and NATS. Timeouts fire early: the test delivers the
/// message the stream is holding.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class CalibrationTests(WidgetsApp app)
{
    private const string RunCommand = "frappe.widgets.calibration.run.v1";
    private const string CancelCommand = "frappe.widgets.calibration.cancel.v1";
    private const string TimedOut = "frappe.widgets._internal.calibration.timed_out";
    private const string CancellationTimedOut = "frappe.widgets._internal.calibration.cancellation_timed_out";

    [Test]
    public async Task RequestedOverHttp_IsAccepted_AndTheWidgetShowsTheOutcome()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var accepted = await client.PostOnceAsync($"widgets/{widget.Value}/calibrations");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await WaitForWidgetAsync(tenant, widget, "calibrated");
        var shown = await client.GetFromJsonAsync<WidgetResponse>(accepted.Headers.Location);
        await Assert.That(shown!.Calibration).IsEqualTo("calibrated");
        var calibration = await SagaAsync<Guid>(tenant, widget, "calibration_id");
        await Assert.That(app.Calibrator.Calibrated(calibration)).IsEqualTo(1);
        await Assert.That(await SagaAsync<bool>(tenant, widget, "completed_at IS NOT NULL")).IsTrue();

        // Everything the process sent belongs to the request that started it.
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(DISTINCT correlation_id) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject LIKE '%calibration%'"
                )
            )
            .IsEqualTo(1);

        // And names who made it, however many messages ago that was.
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT string_agg(DISTINCT concat_ws(':', initiator_type, initiator_id), ',') FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject LIKE '%calibration%' AND causation_id IS NOT NULL"
                )
            )
            .IsEqualTo($"person:{new TestSession().Subject}");
    }

    [Test]
    public async Task Refused_ReleasesTheWidget_AndTheNextAttemptHasItsOwnId()
    {
        var (tenant, widget) = await ArrangeAsync();
        app.Calibrator.Refuse(widget.Value);

        var first = await RequestAsync(tenant, widget);
        await WaitForWidgetAsync(tenant, widget, "none");
        var second = await RequestAsync(tenant, widget);

        await WaitForStatusAsync(tenant, second, "rejected");
        await Assert.That(second).IsNotEqualTo(first);
        await Assert.That(app.Calibrator.Calibrated(first)).IsEqualTo(0);
    }

    [Test]
    public async Task Timeout_AsksForTheCancellation_AndOnlyTheConfirmedReversalReleasesTheWidget()
    {
        var (tenant, widget) = await ArrangeAsync();
        app.Calibrator.Hold(widget.Value);
        var calibration = await RequestAsync(tenant, widget);
        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(app.Calibrator.Posts(calibration) > 0),
            "the provider is asked to calibrate"
        );

        await FireAsync(tenant, TimedOut);
        await FrappeApp.WaitUntilAsync(
            () => CalibrationAsync<bool>(tenant, calibration, "cancel_requested"),
            "the cancellation is noted while the provider works"
        );
        await FireAsync(tenant, CancellationTimedOut);

        // No timer compensated: the widget is still taken and the process is still open.
        await Assert.That(await WidgetAsync(tenant, widget)).IsEqualTo("running");
        await Assert.That(await SagaAsync<bool>(tenant, widget, "completed_at IS NULL")).IsTrue();

        app.Calibrator.Release(widget.Value);

        await WaitForWidgetAsync(tenant, widget, "none");
        await Assert.That(await CalibrationAsync<string>(tenant, calibration, "status")).IsEqualTo("reverted");
        await Assert.That(app.Calibrator.Calibrated(calibration)).IsEqualTo(1);
        await Assert.That(app.Calibrator.Undone(calibration)).IsEqualTo(1);
        await Assert.That(await app.Broker.DeadLettersAsync("widgets", tenant)).IsEmpty();
    }

    [Test]
    public async Task KilledBetweenTheProvidersAnswerAndTheCommit_AsksBeforeItRepeats_AndHasOneEffect()
    {
        var (tenant, widget) = await ArrangeAsync();
        app.GatewayCrashes.CrashNext(widget.Value, times: 2);

        var calibration = await RequestAsync(tenant, widget);

        await WaitForWidgetAsync(tenant, widget, "calibrated");
        await Assert.That(app.GatewayCrashes.Fired(widget.Value)).IsEqualTo(2);
        await Assert.That(app.Calibrator.Calibrated(calibration)).IsEqualTo(1);
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(1);
        await Assert.That(app.Calibrator.Lookups(calibration)).IsEqualTo(2);
    }

    [Test]
    public async Task ManualReversal_NeedsStepUp_AndAKillInTheMiddleUndoesOnce()
    {
        var (tenant, widget) = await ArrangeAsync();
        var calibration = await RequestAsync(tenant, widget);
        await WaitForWidgetAsync(tenant, widget, "calibrated");
        using var plain = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var fresh = app.Http(
            new TestSession
            {
                Memberships = [tenant],
                Permissions = WidgetsClient.Permissions,
                ProvenAt = TimeProvider.System.GetUtcNow(),
            },
            tenant
        );

        using var refused = await plain.PostOnceAsync($"calibrations/{calibration}/reversal");
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        app.GatewayCrashes.CrashNext(widget.Value, times: 1);
        using var accepted = await fresh.PostOnceAsync($"calibrations/{calibration}/reversal");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await WaitForStatusAsync(tenant, calibration, "reverted");
        await Assert.That(app.GatewayCrashes.Fired(widget.Value)).IsEqualTo(1);
        await Assert.That(app.Calibrator.Undone(calibration)).IsEqualTo(1);
    }

    [Test]
    public async Task CommandReplayedForASettledAttempt_NeverReachesTheProvider()
    {
        var (tenant, widget) = await ArrangeAsync();
        app.Calibrator.Refuse(widget.Value);
        var calibration = await RequestAsync(tenant, widget);
        await WaitForWidgetAsync(tenant, widget, "none");
        var replay = Envelope(tenant, RunCommand);

        await app.Broker.PublishAsync(new RunCalibrationV1(calibration, widget.Value), replay);

        await WaitForInboxAsync(replay.Id);
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(1);
        await Assert.That(app.Calibrator.Lookups(calibration)).IsEqualTo(0);
        await Assert.That(await app.Broker.DeadLettersAsync("widgets", tenant)).IsEmpty();
    }

    [Test]
    public async Task CancellationThatOvertakesItsCommand_PreventsIt()
    {
        var (tenant, widget) = await ArrangeAsync();
        var calibration = Guid.CreateVersion7();
        var cancel = Envelope(tenant, CancelCommand);
        var run = Envelope(tenant, RunCommand);

        await app.Broker.PublishAsync(new CancelCalibrationV1(calibration, widget.Value), cancel);
        await WaitForInboxAsync(cancel.Id);
        await app.Broker.PublishAsync(new RunCalibrationV1(calibration, widget.Value), run);
        await WaitForInboxAsync(run.Id);

        await Assert.That(await CalibrationAsync<string>(tenant, calibration, "status")).IsEqualTo("cancelled");
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(0);
    }

    [Test]
    public async Task CommandPastItsDeadline_ExpiresWithoutCallingTheProvider()
    {
        var (tenant, widget) = await ArrangeAsync();
        var calibration = Guid.CreateVersion7();
        var run = Envelope(tenant, RunCommand) with { ExpiresAt = TimeProvider.System.GetUtcNow().AddSeconds(-1) };

        await app.Broker.PublishAsync(new RunCalibrationV1(calibration, widget.Value), run);

        await WaitForStatusAsync(tenant, calibration, "expired");
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(0);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject = 'frappe.widgets.calibration.expired.v1'"
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task MessageOlderThanTheProvidersMemory_GoesToTheDeadLetters_WithoutACall()
    {
        var (tenant, widget) = await ArrangeAsync();
        var calibration = Guid.CreateVersion7();
        var old = Envelope(tenant, RunCommand) with { Time = TimeProvider.System.GetUtcNow().AddHours(-25) };

        await app.Broker.PublishAsync(new RunCalibrationV1(calibration, widget.Value), old);

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", tenant)).Count == 1,
            "the message is dead-lettered"
        );
        var letter = (await app.Broker.DeadLettersAsync("widgets", tenant))[0];
        await Assert
            .That(letter.Headers[DeadLetterHeaders.ErrorCode])
            .IsEqualTo("platform.messaging.key_retention_exceeded");
        await Assert.That(letter.Headers[DeadLetterHeaders.Deliveries]).IsEqualTo("1");
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(0);
    }

    [Test]
    public async Task MessageScheduledLongAgo_IsAsOldAsItsDueTime()
    {
        var (tenant, widget) = await ArrangeAsync();
        var calibration = Guid.CreateVersion7();
        var now = TimeProvider.System.GetUtcNow();
        var due = Envelope(tenant, RunCommand) with { Time = now.AddDays(-3), DeliverAt = now };

        await app.Broker.PublishAsync(new RunCalibrationV1(calibration, widget.Value), due);

        await WaitForInboxAsync(due.Id);
        await Assert.That(app.Calibrator.Posts(calibration)).IsEqualTo(1);
    }

    [Test]
    public async Task ScheduledMessage_IsHeldByTheStreamUntilItIsDue_AndArrivesOnce()
    {
        var (tenant, widget) = await ArrangeAsync();
        var due = TimeProvider.System.GetUtcNow().AddSeconds(3);
        await app.WidgetsClientFor(tenant)
            .ChangeAsync(
                (services, _) =>
                {
                    services
                        .GetRequiredService<IMessageScheduler>()
                        .Schedule(new WidgetInspectionRequested(widget.Value), due);
                    return ValueTask.FromResult(Result.Success);
                }
            );

        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, widget.Value)).Contains("inspected", StringComparer.Ordinal),
            "the scheduled message arrives"
        );

        await Assert.That(TimeProvider.System.GetUtcNow()).IsGreaterThanOrEqualTo(due);
        await Assert
            .That((await app.LedgerAsync(tenant, widget.Value)).Count(kind => kind is "inspected"))
            .IsEqualTo(1);
    }

    private static MessageEnvelope Envelope(TenantId tenant, string subject) =>
        new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.widgets",
            Type = subject,
            Time = TimeProvider.System.GetUtcNow(),
            TenantId = tenant,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };

    private async Task<(TenantId Tenant, WidgetId Widget)> ArrangeAsync()
    {
        var tenant = await app.NewTenantAsync();
        return (tenant, await app.WidgetsClientFor(tenant).AssembleAsync());
    }

    private async Task<Guid> RequestAsync(TenantId tenant, WidgetId widget)
    {
        var outcome = await app.WidgetsClientFor(tenant)
            .SendAsync<RequestCalibration, Result<CalibrationId>>(new(widget));
        return outcome.Value!.Value.Value;
    }

    /// <summary>Waits until the stream holds a timeout of this tenant, and delivers it.</summary>
    private async Task FireAsync(TenantId tenant, string subject)
    {
        var id = Guid.Empty;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                id = await app.ScalarAsOwnerAsync<Guid>(
                    $"SELECT id FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{subject}' AND deliver_at > now() AND published_at IS NOT NULL"
                );
                return id != Guid.Empty;
            },
            $"the stream holds {subject}"
        );
        await app.Broker.DeliverNowAsync("widgets", id);
        await WaitForInboxAsync(id.ToString("D"));
    }

    private Task WaitForInboxAsync(string messageId) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.inbox_messages WHERE message_id = '{messageId}'"
                ) == 1,
            $"message {messageId} is handled"
        );

    private Task WaitForWidgetAsync(TenantId tenant, WidgetId widget, string calibration) =>
        FrappeApp.WaitUntilAsync(
            async () => string.Equals(await WidgetAsync(tenant, widget), calibration, StringComparison.Ordinal),
            $"the widget's calibration is {calibration}"
        );

    private Task WaitForStatusAsync(TenantId tenant, Guid calibration, string status) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                string.Equals(
                    await CalibrationAsync<string>(tenant, calibration, "status"),
                    status,
                    StringComparison.Ordinal
                ),
            $"the calibration is {status}"
        );

    private Task<string?> WidgetAsync(TenantId tenant, WidgetId widget) =>
        app.ScalarAsRuntimeAsync<string>(
            tenant,
            $"SELECT calibration FROM widgets.widgets WHERE id = '{widget.Value}'"
        );

    private Task<T?> CalibrationAsync<T>(TenantId tenant, Guid calibration, string select) =>
        app.ScalarAsRuntimeAsync<T>(tenant, $"SELECT {select} FROM widgets.calibrations WHERE id = '{calibration}'");

    private Task<T?> SagaAsync<T>(TenantId tenant, WidgetId widget, string select) =>
        app.ScalarAsRuntimeAsync<T>(
            tenant,
            $"SELECT {select} FROM widgets.calibrate_widget_sagas WHERE widget_id = '{widget.Value}'"
        );
}
