using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Application.Widgets.ArchiveWidget;

internal sealed class WidgetArchivedPublisher : IPublisher<WidgetArchived, WidgetStatusChangedV1>
{
    public const string Status = "archived";

    public WidgetStatusChangedV1 Map(WidgetArchived domainEvent) =>
        new(domainEvent.WidgetId.Value, Status, domainEvent.ArchivedAt);
}
