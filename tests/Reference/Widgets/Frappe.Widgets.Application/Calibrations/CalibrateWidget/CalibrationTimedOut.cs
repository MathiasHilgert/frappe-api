using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

/// <summary>Module-private: the attempt took too long, so it is cancelled.</summary>
[InternalMessage("calibration.timed_out")]
internal sealed record CalibrationTimedOut() : IInternalMessage;
