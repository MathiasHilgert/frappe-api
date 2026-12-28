using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.owner_invitation.sent")]
internal sealed record OwnerInvited(
    BusinessId BusinessId,
    OwnerInvitationId InvitationId,
    PersonId InvitedBy,
    DateTimeOffset InvitedAt,
    DateTimeOffset ExpiresAt
) : IDomainEvent;
