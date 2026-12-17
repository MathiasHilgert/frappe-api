using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

/// <summary>Module-private: nobody confirmed the cancellation in time.</summary>
[InternalMessage("calibration.cancellation_timed_out")]
internal sealed record CancellationTimedOut() : IInternalMessage;
