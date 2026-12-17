using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets.Events;

internal sealed record WidgetCalibrated(WidgetId WidgetId) : IDomainEvent;
