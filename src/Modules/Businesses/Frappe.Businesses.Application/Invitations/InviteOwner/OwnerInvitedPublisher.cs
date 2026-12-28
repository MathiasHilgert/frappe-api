using Frappe.Businesses.Contracts.Events;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.InviteOwner;

internal sealed class OwnerInvitedPublisher : IPublisher<OwnerInvited, OwnerInvitedV1>
{
    public OwnerInvitedV1 Map(OwnerInvited domainEvent) =>
        new(
            domainEvent.BusinessId.Value,
            domainEvent.InvitationId.Value,
            domainEvent.InvitedBy.Value,
            domainEvent.InvitedAt,
            domainEvent.ExpiresAt
        );
}
