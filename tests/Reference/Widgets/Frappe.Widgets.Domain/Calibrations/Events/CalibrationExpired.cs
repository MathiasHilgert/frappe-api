using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Calibrations.Events;

/// <summary>The deadline passed before the attempt started: the provider was never called.</summary>
[Metric("widgets.calibration.expired")]
internal sealed record CalibrationExpired(CalibrationId CalibrationId, WidgetId WidgetId, DateTimeOffset ExpiredAt)
    : IDomainEvent;
