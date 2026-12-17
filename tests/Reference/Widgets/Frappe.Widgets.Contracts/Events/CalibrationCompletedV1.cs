using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The provider calibrated the widget.</summary>
[Event("widgets.calibration.completed")]
public sealed record CalibrationCompletedV1(Guid CalibrationId, Guid WidgetId, DateTimeOffset CompletedAt)
    : IIntegrationEvent;
