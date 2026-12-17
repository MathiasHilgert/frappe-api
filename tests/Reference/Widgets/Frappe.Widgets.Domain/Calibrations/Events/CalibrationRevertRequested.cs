using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>A completed calibration has to be undone at the provider.</summary>
[Metric("widgets.calibration.revert_requested")]
internal sealed record CalibrationRevertRequested(CalibrationId CalibrationId, DateTimeOffset RequestedAt)
    : IDomainEvent;
