using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets.Events;

[Metric("widgets.widget.archived")]
internal sealed record WidgetArchived(WidgetId WidgetId, DateTimeOffset ArchivedAt) : IDomainEvent;
