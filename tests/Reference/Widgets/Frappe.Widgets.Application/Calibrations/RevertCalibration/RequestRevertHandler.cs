using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

internal sealed class RequestRevertHandler(ICalibrationRepository calibrations, TimeProvider time)
    : ICommandHandler<RequestRevert, Result<WidgetId>>
{
    public async ValueTask<Result<WidgetId>> Handle(RequestRevert command, CancellationToken cancellationToken)
    {
        var calibration = await calibrations.GetAsync(command.CalibrationId, cancellationToken);
        if (calibration is null)
            return CalibrationErrors.NotFound(command.CalibrationId);

        var requested = calibration.RequestRevert(time.GetUtcNow());
        return requested.IsFailure ? requested.Error : calibration.WidgetId;
    }
}
