using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.owner_invitation.accepted")]
internal sealed record OwnerJoined(
    BusinessId BusinessId,
    PersonId PersonId,
    OwnerInvitationId InvitationId,
    DateTimeOffset JoinedAt
) : IDomainEvent;
