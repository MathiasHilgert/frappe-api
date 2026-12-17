using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The provider undid a completed calibration.</summary>
[Event("widgets.calibration.reverted")]
public sealed record CalibrationRevertedV1(Guid CalibrationId, Guid WidgetId, DateTimeOffset RevertedAt)
    : IIntegrationEvent;
