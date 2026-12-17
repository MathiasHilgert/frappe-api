using Frappe.Platform.Contracts;
using Frappe.Widgets.Contracts.Events;

namespace Frappe.Widgets.Contracts.Commands;

/// <summary>Asks for one attempt at calibrating a widget. An attempt that expires before it starts never runs.</summary>
[Command("widgets.calibration.run"), ExpiresWith<CalibrationExpiredV1>]
public sealed record RunCalibrationV1(Guid CalibrationId, Guid WidgetId) : IIntegrationCommand;
