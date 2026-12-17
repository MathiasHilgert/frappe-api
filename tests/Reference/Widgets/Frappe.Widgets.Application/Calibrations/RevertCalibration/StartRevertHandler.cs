using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

internal sealed class StartRevertHandler(ICalibrationRepository calibrations)
    : ICommandHandler<StartRevert, Result<CalibrationCall>>
{
    public async ValueTask<Result<CalibrationCall>> Handle(StartRevert command, CancellationToken cancellationToken)
    {
        var calibration = await calibrations.GetAsync(command.CalibrationId, cancellationToken);
        if (calibration is null)
            return CalibrationErrors.NotFound(command.CalibrationId);

        var resumed = calibration.StartRevert();
        return resumed.IsFailure
            ? resumed.Error
            : new CalibrationCall(calibration.Id, calibration.WidgetId, Resume: resumed.Value);
    }
}
