using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

[ExternalEffect(KeyRetentionHours = 24)]
internal sealed class RevertCalibrationHandler(
    IUnitOfWorkScope unitOfWork,
    ICommandHandler<StartRevert, Result<CalibrationCall>> start,
    ICalibrationGateway gateway,
    ICommandHandler<RecordRevert, Result> record
) : ICommandHandler<RevertCalibration, Result>
{
    public async ValueTask<Result> Handle(RevertCalibration command, CancellationToken cancellationToken)
    {
        var started = await unitOfWork.RunAsync(
            token => start.Handle(new(command.CalibrationId), token),
            writesInbox: false,
            cancellationToken
        );
        if (started.IsFailure)
            return started.Error;

        await gateway.RevertAsync(started.Value, cancellationToken);
        return await unitOfWork.RunAsync(
            token => record.Handle(new(command.CalibrationId), token),
            writesInbox: true,
            cancellationToken
        );
    }
}
