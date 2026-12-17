using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

/// <summary>
/// Start, call, record: two short units of work with the provider's call between them. Only the second records the
/// message as handled, so a crash anywhere before it is redelivered and resumes.
/// </summary>
[ExternalEffect(KeyRetentionHours = 24)]
internal sealed class RunCalibrationHandler(
    IUnitOfWorkScope unitOfWork,
    ICommandHandler<StartCalibration, Result<CalibrationCall?>> start,
    ICalibrationGateway gateway,
    ICommandHandler<RecordCalibrationOutcome, Result> record
) : ICommandHandler<RunCalibration, Result>
{
    public async ValueTask<Result> Handle(RunCalibration command, CancellationToken cancellationToken)
    {
        var started = await unitOfWork.RunAsync(
            token => start.Handle(new(command.CalibrationId, command.WidgetId, command.Expired), token),
            writesInbox: false,
            cancellationToken
        );
        if (started.IsFailure)
            return started.Error;

        // Expired before it started: the expiry is committed and the provider is never called.
        if (started.Value is not { } call)
            return Result.Success;

        var outcome = await gateway.CalibrateAsync(call, cancellationToken);
        return await unitOfWork.RunAsync(
            token => record.Handle(new(command.CalibrationId, outcome), token),
            writesInbox: true,
            cancellationToken
        );
    }
}
