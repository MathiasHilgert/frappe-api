using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The deadline passed before the attempt started: the provider was never called.</summary>
[Event("widgets.calibration.expired")]
public sealed record CalibrationExpiredV1(Guid CalibrationId, Guid WidgetId, DateTimeOffset ExpiredAt)
    : IIntegrationEvent;
