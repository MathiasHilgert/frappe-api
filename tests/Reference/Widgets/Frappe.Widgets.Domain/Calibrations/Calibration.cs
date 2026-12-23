using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations.Events;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations;

/// <summary>
/// One attempt at an operation an external provider performs and nobody can roll back. Its states decide what each
/// message means whenever it arrives: late, twice or out of order.
/// </summary>
[AuditReadBy("widgets.widget.view")]
internal sealed class Calibration : AggregateRoot<CalibrationId>
{
    private Calibration(CalibrationId id, WidgetId widgetId, CalibrationStatus status)
        : base(id)
    {
        WidgetId = widgetId;
        Status = status;
    }

    public WidgetId WidgetId { get; private set; }

    public CalibrationStatus Status { get; private set; }

    /// <summary>A cancellation arrived while the provider was working. It applies when the outcome is known.</summary>
    public bool CancelRequested { get; private set; }

    /// <summary>The provider may already have been asked to revert, so the next try asks before it repeats.</summary>
    public bool RevertStarted { get; private set; }

    public static Calibration Start(CalibrationId id, WidgetId widgetId) =>
        new(id, widgetId, CalibrationStatus.Running);

    /// <summary>The deadline passed before anything started, so the provider is never called.</summary>
    public static Calibration Expire(CalibrationId id, WidgetId widgetId, DateTimeOffset now)
    {
        var calibration = new Calibration(id, widgetId, CalibrationStatus.Expired);
        calibration.Raise(new CalibrationExpired(id, widgetId, now));
        return calibration;
    }

    /// <summary>A cancellation that overtook the start: the start finds it and does nothing.</summary>
    public static Calibration CancelBeforeStart(CalibrationId id, WidgetId widgetId, DateTimeOffset now)
    {
        var calibration = new Calibration(id, widgetId, CalibrationStatus.Cancelled);
        calibration.Raise(new CalibrationCancelled(id, widgetId, now));
        return calibration;
    }

    public Result RecordOutcome(CalibrationOutcome outcome, DateTimeOffset now)
    {
        if (Status != CalibrationStatus.Running)
            return CalibrationErrors.AlreadySettled(Id);

        if (outcome == CalibrationOutcome.Rejected)
        {
            Status = CalibrationStatus.Rejected;
            Raise(new CalibrationRejected(Id, WidgetId, now));
            return Result.Success;
        }

        Status = CalibrationStatus.Completed;
        Raise(new CalibrationCompleted(Id, WidgetId, now));
        if (CancelRequested)
            Raise(new CalibrationRevertRequested(Id, now));

        return Result.Success;
    }

    public Result Cancel(DateTimeOffset now)
    {
        switch (Status)
        {
            case CalibrationStatus.Running:
                CancelRequested = true;
                return Result.Success;
            case CalibrationStatus.Completed:
                Raise(new CalibrationRevertRequested(Id, now));
                return Result.Success;
            default:
                return CalibrationErrors.AlreadySettled(Id);
        }
    }

    public Result RequestRevert(DateTimeOffset now)
    {
        if (Status != CalibrationStatus.Completed)
            return CalibrationErrors.NotCompleted(Id);

        Raise(new CalibrationRevertRequested(Id, now));
        return Result.Success;
    }

    /// <summary>Opens the reversal, and answers whether an earlier try may already have reached the provider.</summary>
    public Result<bool> StartRevert()
    {
        if (Status != CalibrationStatus.Completed)
            return CalibrationErrors.AlreadySettled(Id);

        var resumed = RevertStarted;
        RevertStarted = true;
        return resumed;
    }

    public Result RecordRevert(DateTimeOffset now)
    {
        if (Status != CalibrationStatus.Completed)
            return CalibrationErrors.AlreadySettled(Id);

        Status = CalibrationStatus.Reverted;
        Raise(new CalibrationReverted(Id, WidgetId, now));
        return Result.Success;
    }
}
