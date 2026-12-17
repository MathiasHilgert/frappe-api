using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The attempt was cancelled before it reached the provider.</summary>
[Event("widgets.calibration.cancelled")]
public sealed record CalibrationCancelledV1(Guid CalibrationId, Guid WidgetId, DateTimeOffset CancelledAt)
    : IIntegrationEvent;
