using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>The provider calibrated the widget.</summary>
[Metric("widgets.calibration.completed")]
internal sealed record CalibrationCompleted(CalibrationId CalibrationId, WidgetId WidgetId, DateTimeOffset CompletedAt)
    : IDomainEvent;
