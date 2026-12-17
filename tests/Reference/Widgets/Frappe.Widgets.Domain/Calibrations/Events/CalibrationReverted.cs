using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>The provider undid a completed calibration.</summary>
[Metric("widgets.calibration.reverted")]
internal sealed record CalibrationReverted(CalibrationId CalibrationId, WidgetId WidgetId, DateTimeOffset RevertedAt)
    : IDomainEvent;
