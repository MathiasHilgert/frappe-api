using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Commands;

/// <summary>Cancels an attempt: prevents it if it has not started, and reverts it if it completes or completed.</summary>
[Command("widgets.calibration.cancel")]
public sealed record CancelCalibrationV1(Guid CalibrationId, Guid WidgetId) : IIntegrationCommand;
