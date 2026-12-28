using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.AcceptInvitation;

internal sealed class OwnerAddedPublisher : IPublisher<OwnerJoined, OwnerAddedV1>
{
    public OwnerAddedV1 Map(OwnerJoined domainEvent) =>
        new(domainEvent.BusinessId.Value, domainEvent.PersonId.Value, domainEvent.JoinedAt);
}
