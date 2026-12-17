using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Application.Widgets.AssembleWidget;

internal sealed class WidgetAssembledPublisher : IPublisher<WidgetAssembled, WidgetAssembledV1>
{
    public WidgetAssembledV1 Map(WidgetAssembled domainEvent) =>
        new(domainEvent.WidgetId.Value, domainEvent.Name.Value, domainEvent.Parts.Count, domainEvent.AssembledAt);
}
