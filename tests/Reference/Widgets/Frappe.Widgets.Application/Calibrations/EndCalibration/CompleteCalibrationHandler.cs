using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.EndCalibration;

internal sealed class CompleteCalibrationHandler(IWidgetRepository widgets)
    : ICommandHandler<CompleteCalibration, Result>
{
    public async ValueTask<Result> Handle(CompleteCalibration command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        return widget is null ? WidgetErrors.NotFound(command.WidgetId) : widget.CompleteCalibration();
    }
}
