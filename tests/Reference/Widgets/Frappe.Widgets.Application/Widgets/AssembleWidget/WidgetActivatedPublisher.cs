using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Widgets.Events;

namespace Frappe.Widgets.Application.Widgets.AssembleWidget;

/// <summary>One domain event may publish more than one integration event: here the fact and the status snapshot.</summary>
internal sealed class WidgetActivatedPublisher : IPublisher<WidgetAssembled, WidgetStatusChangedV1>
{
    public const string Status = "active";

    public WidgetStatusChangedV1 Map(WidgetAssembled domainEvent) =>
        new(domainEvent.WidgetId.Value, Status, domainEvent.AssembledAt);
}
