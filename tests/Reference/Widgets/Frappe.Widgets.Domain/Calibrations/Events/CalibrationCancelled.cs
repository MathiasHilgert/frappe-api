using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>The attempt was cancelled before it reached the provider.</summary>
[Metric("widgets.calibration.cancelled")]
internal sealed record CalibrationCancelled(CalibrationId CalibrationId, WidgetId WidgetId, DateTimeOffset CancelledAt)
    : IDomainEvent;
