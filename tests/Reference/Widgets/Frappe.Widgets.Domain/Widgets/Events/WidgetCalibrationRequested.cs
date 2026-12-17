using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Domain.Widgets.Events;

[Metric("widgets.widget.calibration_requested")]
internal sealed record WidgetCalibrationRequested(
    WidgetId WidgetId,
    CalibrationId CalibrationId,
    DateTimeOffset RequestedAt
) : IDomainEvent;
