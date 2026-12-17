using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ports;

/// <summary>One call to the provider. Its idempotency key and external reference derive from the attempt's id.</summary>
/// <param name="CalibrationId">The attempt.</param>
/// <param name="WidgetId">The widget being calibrated.</param>
/// <param name="Resume">An earlier try may have reached the provider, so the adapter asks before it repeats.</param>
internal sealed record CalibrationCall(CalibrationId CalibrationId, WidgetId WidgetId, bool Resume);
