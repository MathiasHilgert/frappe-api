using System.Diagnostics.Metrics;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Testing.Sagas;
using Frappe.Widgets.Application;
using Frappe.Widgets.Application.Calibrations.CalibrateWidget;
using Frappe.Widgets.Application.Calibrations.EndCalibration;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Contracts.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Widgets.UnitTests.Calibrations;

public sealed class CalibrateWidgetSagaTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _calibration = Guid.CreateVersion7();
    private readonly Guid _widget = Guid.CreateVersion7();
    private readonly StubHandler<CompleteCalibration> _complete = new();
    private readonly StubHandler<AbandonCalibration> _abandon = new();
    private readonly SagaHarness<CalibrateWidgetSaga, CalibrateWidgetState> _saga;

    public CalibrateWidgetSagaTests() =>
        _saga = new(services =>
        {
            services.AddSingleton<ICommandHandler<CompleteCalibration, Result>>(_complete);
            services.AddSingleton<ICommandHandler<AbandonCalibration, Result>>(_abandon);
        });

    /// <summary>The events that confirm the calibration did not happen, or was undone.</summary>
    public static IEnumerable<Func<Guid, Guid, object>> Confirmations() =>
        [
            (id, widget) => new CalibrationRejectedV1(id, widget, Now),
            (id, widget) => new CalibrationCancelledV1(id, widget, Now),
            (id, widget) => new CalibrationRevertedV1(id, widget, Now),
            (id, widget) => new CalibrationExpiredV1(id, widget, Now),
        ];

    [Test]
    public async Task Start_SendsTheCommandWithADeadlineShorterThanItsOwnTimeout()
    {
        await SucceedsAsync(StartAsync());

        var sent = _saga.Sent.Single();
        var timeout = _saga.Timeouts.Single();
        await Assert.That(sent.Message).IsEqualTo(new RunCalibrationV1(_calibration, _widget));
        await Assert.That(timeout.Message).IsEqualTo(new CalibrationTimedOut());
        await Assert.That(sent.ExpiresIn!.Value).IsLessThan(timeout.After - TimeSpan.FromSeconds(30));
        await Assert.That(_saga.State.CalibrationId).IsEqualTo(_calibration);
    }

    [Test]
    public async Task Completed_WhileRunning_CompletesTheWidgetAndTheSaga()
    {
        await SucceedsAsync(StartAsync());

        await SucceedsAsync(_saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now)));

        await Assert.That(_complete.Handled.Single().WidgetId.Value).IsEqualTo(_widget);
        await Assert.That(_abandon.Handled).IsEmpty();
        await Assert.That(_saga.State.IsCompleted).IsTrue();
    }

    [Test]
    public async Task Timeout_OnlyAsksForTheCancellation_AndWaitsAgain()
    {
        await SucceedsAsync(StartAsync());

        await SucceedsAsync(_saga.TimeoutAsync(new CalibrationTimedOut()));

        await Assert.That(_saga.Sent.Single().Message).IsEqualTo(new CancelCalibrationV1(_calibration, _widget));
        await Assert.That(_saga.Sent.Single().ExpiresIn).IsNull();
        await Assert.That(_saga.Timeouts.Single().Message).IsEqualTo(new CancellationTimedOut());
        await Assert.That(_abandon.Handled).IsEmpty();
        await Assert.That(_saga.State.IsCompleted).IsFalse();
    }

    [Test]
    public async Task Completed_AfterTheCancellationWasRequested_ChangesNothing_AndTheReversalEndsIt()
    {
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(_saga.TimeoutAsync(new CalibrationTimedOut()));

        await SucceedsAsync(_saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now)));
        await Assert.That(_complete.Handled).IsEmpty();
        await Assert.That(_saga.State.IsCompleted).IsFalse();

        await SucceedsAsync(_saga.HandleAsync(new CalibrationRevertedV1(_calibration, _widget, Now)));
        await Assert.That(_abandon.Handled.Single().WidgetId.Value).IsEqualTo(_widget);
        await Assert.That(_saga.State.IsCompleted).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(Confirmations))]
    public async Task Confirmation_ReleasesTheWidget_BeforeAndAfterTheTimeout(Func<Guid, Guid, object> confirmation)
    {
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(HandleAsync(confirmation(_calibration, _widget)));
        await Assert.That(_abandon.Handled.Count).IsEqualTo(1);
        await Assert.That(_saga.State.IsCompleted).IsTrue();

        var late = new CalibrateWidgetSagaTests();
        await SucceedsAsync(late.StartAsync());
        await SucceedsAsync(late._saga.TimeoutAsync(new CalibrationTimedOut()));
        await SucceedsAsync(late.HandleAsync(confirmation(late._calibration, late._widget)));
        await Assert.That(late._abandon.Handled.Count).IsEqualTo(1);
        await Assert.That(late._saga.State.IsCompleted).IsTrue();
    }

    [Test]
    [NotInParallel(nameof(WidgetsTelemetry))]
    public async Task CancellationTimeout_RecordsTheAlert_AndLeavesTheSagaOpenForAPerson()
    {
        using var metrics = new SagaMetrics();
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(_saga.TimeoutAsync(new CalibrationTimedOut()));
        await Assert.That(metrics.Of("frappe.widgets.calibration.cancellation_unconfirmed")).IsEqualTo(0);

        await SucceedsAsync(_saga.TimeoutAsync(new CancellationTimedOut()));

        await Assert.That(metrics.Of("frappe.widgets.calibration.cancellation_unconfirmed")).IsEqualTo(1);
        await Assert.That(metrics.Of("frappe.platform.saga.expired")).IsEqualTo(1);
        await Assert.That(_abandon.Handled).IsEmpty();
        await Assert.That(_saga.State.IsCompleted).IsFalse();
    }

    [Test]
    public async Task FailedHandler_FailsTheStep_AndLeavesTheSagaWaiting()
    {
        await SucceedsAsync(StartAsync());
        _complete.Answer = WidgetErrors.NotFound(new WidgetId(_widget));

        var result = await _saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now));

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(_saga.State.IsCompleted).IsFalse();
        await Assert.That(_saga.State.Status).IsEqualTo(CalibrateWidgetStatus.Running);
    }

    [Test]
    public async Task MessagesNobodyWaitsFor_AreDropped()
    {
        // Unknown saga.
        await SucceedsAsync(_saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now)));
        await Assert.That(_saga.Count).IsEqualTo(0);

        // A repeated start, while running and after the end; then a late event and a late timeout.
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(StartAsync());
        await Assert.That(_saga.Sent).IsEmpty();
        await SucceedsAsync(_saga.HandleAsync(new CalibrationRejectedV1(_calibration, _widget, Now)));
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(_saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now)));
        await SucceedsAsync(_saga.TimeoutAsync(new CalibrationTimedOut()));

        await Assert.That(_saga.Count).IsEqualTo(1);
        await Assert.That(_saga.Sent).IsEmpty();
        await Assert.That(_complete.Handled).IsEmpty();
        await Assert.That(_abandon.Handled.Count).IsEqualTo(1);
    }

    [Test]
    public async Task EveryStep_MovesTheVersion_EvenOneThatChangesNothing()
    {
        await SucceedsAsync(StartAsync());
        await SucceedsAsync(_saga.TimeoutAsync(new CalibrationTimedOut()));
        var before = _saga.State.Version;

        await SucceedsAsync(_saga.HandleAsync(new CalibrationCompletedV1(_calibration, _widget, Now)));

        await Assert.That(_saga.State.Version).IsEqualTo(before + 1);
    }

    private static async Task SucceedsAsync(Task<Result> step)
    {
        var result = await step;
        await Assert.That(result.IsSuccess).IsTrue();
    }

    private Task<Result> StartAsync() => _saga.HandleAsync(new CalibrationRequested(_calibration, _widget));

    private Task<Result> HandleAsync(object confirmation) =>
        confirmation switch
        {
            CalibrationRejectedV1 rejected => _saga.HandleAsync(rejected),
            CalibrationCancelledV1 cancelled => _saga.HandleAsync(cancelled),
            CalibrationRevertedV1 reverted => _saga.HandleAsync(reverted),
            CalibrationExpiredV1 expired => _saga.HandleAsync(expired),
            _ => throw new ArgumentOutOfRangeException(nameof(confirmation)),
        };

    /// <summary>Adds up the counters of the process while it lives.</summary>
    private sealed class SagaMetrics : IDisposable
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _totals = new(
            StringComparer.Ordinal
        );

        private readonly MeterListener _listener = new();

        public SagaMetrics()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name.StartsWith("Frappe.", StringComparison.Ordinal))
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>(
                (instrument, value, _, _) => _totals.AddOrUpdate(instrument.Name, value, (_, total) => total + value)
            );
            _listener.Start();
        }

        public long Of(string name) => _totals.GetValueOrDefault(name);

        public void Dispose() => _listener.Dispose();
    }
}
