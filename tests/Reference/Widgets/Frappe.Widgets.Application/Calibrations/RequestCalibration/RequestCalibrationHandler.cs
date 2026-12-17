using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.RequestCalibration;

internal sealed class RequestCalibrationHandler(IWidgetRepository widgets, TimeProvider time)
    : ICommandHandler<RequestCalibration, Result<CalibrationId>>
{
    public async ValueTask<Result<CalibrationId>> Handle(
        RequestCalibration command,
        CancellationToken cancellationToken
    )
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        return widget.RequestCalibration(time.GetUtcNow());
    }
}
