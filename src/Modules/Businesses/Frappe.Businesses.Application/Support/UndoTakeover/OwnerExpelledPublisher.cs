using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.UndoTakeover;

internal sealed class OwnerExpelledPublisher : IPublisher<OwnerExpelled, OwnerRemovedV1>
{
    public OwnerRemovedV1 Map(OwnerExpelled domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PersonId.Value, domainEvent.ExpelledAt);
}
