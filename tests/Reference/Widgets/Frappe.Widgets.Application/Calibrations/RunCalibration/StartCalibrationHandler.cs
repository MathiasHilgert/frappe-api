using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

internal sealed class StartCalibrationHandler(ICalibrationRepository calibrations, TimeProvider time)
    : ICommandHandler<StartCalibration, Result<CalibrationCall?>>
{
    public async ValueTask<Result<CalibrationCall?>> Handle(
        StartCalibration command,
        CancellationToken cancellationToken
    )
    {
        var (id, widgetId, expired) = command;
        var calibration = await calibrations.GetAsync(id, cancellationToken);
        if (calibration is null)
        {
            calibrations.Add(
                expired ? Calibration.Expire(id, widgetId, time.GetUtcNow()) : Calibration.Start(id, widgetId)
            );
            return expired ? null : new CalibrationCall(id, widgetId, Resume: false);
        }

        // One that already started is finished even past its deadline: the provider may have done the work.
        return calibration.Status == CalibrationStatus.Running
            ? new CalibrationCall(id, widgetId, Resume: true)
            : CalibrationErrors.AlreadySettled(id);
    }
}
