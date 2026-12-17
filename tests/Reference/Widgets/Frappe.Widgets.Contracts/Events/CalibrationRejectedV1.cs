using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The provider refused to calibrate the widget.</summary>
[Event("widgets.calibration.rejected")]
public sealed record CalibrationRejectedV1(Guid CalibrationId, Guid WidgetId, DateTimeOffset RejectedAt)
    : IIntegrationEvent;
