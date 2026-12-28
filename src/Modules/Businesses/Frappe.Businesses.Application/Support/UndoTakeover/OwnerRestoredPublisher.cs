using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Support.UndoTakeover;

internal sealed class OwnerRestoredPublisher : IPublisher<OwnerRestored, OwnerAddedV1>
{
    public OwnerAddedV1 Map(OwnerRestored domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PersonId.Value, domainEvent.RestoredAt);
}
