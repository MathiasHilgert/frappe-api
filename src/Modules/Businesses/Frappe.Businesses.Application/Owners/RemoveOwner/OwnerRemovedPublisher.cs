using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Owners.RemoveOwner;

internal sealed class OwnerRemovedPublisher : IPublisher<OwnerRemoved, OwnerRemovedV1>
{
    public OwnerRemovedV1 Map(OwnerRemoved domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PersonId.Value, domainEvent.RemovedAt);
}
