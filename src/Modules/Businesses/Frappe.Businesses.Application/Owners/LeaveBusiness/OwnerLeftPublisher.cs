using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Owners.LeaveBusiness;

internal sealed class OwnerLeftPublisher : IPublisher<OwnerLeft, OwnerRemovedV1>
{
    public OwnerRemovedV1 Map(OwnerLeft domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PersonId.Value, domainEvent.LeftAt);
}
