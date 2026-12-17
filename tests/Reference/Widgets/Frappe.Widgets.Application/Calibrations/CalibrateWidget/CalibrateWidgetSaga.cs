using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Calibrations.EndCalibration;
using Frappe.Widgets.Contracts.Commands;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

/// <summary>
/// Calibrates a widget through a provider whose work cannot be rolled back. A timer never compensates: it only asks
/// for a cancellation, and the widget is released when an event confirms how the attempt really ended.
/// </summary>
internal sealed class CalibrateWidgetSaga(
    ICommandHandler<CompleteCalibration, Result> complete,
    ICommandHandler<AbandonCalibration, Result> abandon
)
    : Saga<CalibrateWidgetState>,
        IStartedBy<CalibrationRequested>,
        IHandles<CalibrationCompletedV1>,
        IHandles<CalibrationRejectedV1>,
        IHandles<CalibrationCancelledV1>,
        IHandles<CalibrationRevertedV1>,
        IHandles<CalibrationExpiredV1>,
        IHandlesTimeout<CalibrationTimedOut>,
        IHandlesTimeout<CancellationTimedOut>
{
    private static readonly TimeSpan StartDeadline = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CalibrationTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan CancellationTimeout = TimeSpan.FromMinutes(10);

    public ValueTask<Result> Handle(
        CalibrationRequested message,
        SagaContext context,
        CancellationToken cancellationToken
    )
    {
        State.WidgetId = message.WidgetId;
        State.Status = CalibrateWidgetStatus.Running;
        context.Send(new RunCalibrationV1(message.CalibrationId, message.WidgetId), expiresIn: StartDeadline);
        context.RequestTimeout(new CalibrationTimedOut(), CalibrationTimeout);
        return ValueTask.FromResult(Result.Success);
    }

    public async ValueTask<Result> Handle(
        CalibrationCompletedV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    )
    {
        // Once a cancellation was requested, what completed is being reverted: only the reversal ends the saga.
        if (State.Status != CalibrateWidgetStatus.Running)
            return Result.Success;

        var completed = await complete.Handle(new(new WidgetId(State.WidgetId)), cancellationToken);
        if (completed.IsFailure)
            return completed;

        State.Status = CalibrateWidgetStatus.Completed;
        context.Complete();
        return Result.Success;
    }

    public ValueTask<Result> Handle(
        CalibrationRejectedV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    ) => AbandonAsync(context, cancellationToken);

    public ValueTask<Result> Handle(
        CalibrationCancelledV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    ) => AbandonAsync(context, cancellationToken);

    public ValueTask<Result> Handle(
        CalibrationRevertedV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    ) => AbandonAsync(context, cancellationToken);

    public ValueTask<Result> Handle(
        CalibrationExpiredV1 message,
        SagaContext context,
        CancellationToken cancellationToken
    ) => AbandonAsync(context, cancellationToken);

    public ValueTask<Result> Timeout(
        CalibrationTimedOut timeout,
        SagaContext context,
        CancellationToken cancellationToken
    )
    {
        State.Status = CalibrateWidgetStatus.CancelRequested;
        context.Send(new CancelCalibrationV1(State.CalibrationId, State.WidgetId));
        context.RequestTimeout(new CancellationTimedOut(), CancellationTimeout);
        return ValueTask.FromResult(Result.Success);
    }

    public ValueTask<Result> Timeout(
        CancellationTimedOut timeout,
        SagaContext context,
        CancellationToken cancellationToken
    )
    {
        context.AfterCommit(() => WidgetsTelemetry.CancellationUnconfirmed.Add(1));
        return ValueTask.FromResult(Result.Success);
    }

    protected override void Correlate(SagaCorrelation<CalibrateWidgetState> by)
    {
        by.Message<CalibrationRequested>(message => message.CalibrationId).ToState(state => state.CalibrationId);
        by.Message<CalibrationCompletedV1>(message => message.CalibrationId).ToState(state => state.CalibrationId);
        by.Message<CalibrationRejectedV1>(message => message.CalibrationId).ToState(state => state.CalibrationId);
        by.Message<CalibrationCancelledV1>(message => message.CalibrationId).ToState(state => state.CalibrationId);
        by.Message<CalibrationRevertedV1>(message => message.CalibrationId).ToState(state => state.CalibrationId);
        by.Message<CalibrationExpiredV1>(message => message.CalibrationId).ToState(state => state.CalibrationId);
    }

    private async ValueTask<Result> AbandonAsync(SagaContext context, CancellationToken cancellationToken)
    {
        var abandoned = await abandon.Handle(new(new WidgetId(State.WidgetId)), cancellationToken);
        if (abandoned.IsFailure)
            return abandoned;

        State.Status = CalibrateWidgetStatus.Completed;
        context.Complete();
        return Result.Success;
    }
}
