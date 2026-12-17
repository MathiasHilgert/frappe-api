using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

/// <summary>Module-private: starts the process of calibrating a widget.</summary>
[InternalMessage("calibration.requested")]
internal sealed record CalibrationRequested(Guid CalibrationId, Guid WidgetId) : IInternalMessage;
