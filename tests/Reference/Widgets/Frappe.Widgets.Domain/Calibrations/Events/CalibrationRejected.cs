using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>The provider refused to calibrate the widget.</summary>
[Metric("widgets.calibration.rejected")]
internal sealed record CalibrationRejected(CalibrationId CalibrationId, WidgetId WidgetId, DateTimeOffset RejectedAt)
    : IDomainEvent;
