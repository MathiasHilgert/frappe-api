using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

/// <summary>Module-private: undo a completed calibration at the provider, outside any unit of work.</summary>
[InternalMessage("calibration.revert_due")]
internal sealed record CalibrationRevertDue(Guid CalibrationId) : IInternalMessage;
