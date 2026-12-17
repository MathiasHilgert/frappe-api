using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.CancelCalibration;

internal sealed class CancelCalibrationHandler(ICalibrationRepository calibrations, TimeProvider time)
    : ICommandHandler<CancelCalibration, Result>
{
    public async ValueTask<Result> Handle(CancelCalibration command, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var calibration = await calibrations.GetAsync(command.CalibrationId, cancellationToken);
        if (calibration is not null)
            return calibration.Cancel(now);

        calibrations.Add(Calibration.CancelBeforeStart(command.CalibrationId, command.WidgetId, now));
        return Result.Success;
    }
}
