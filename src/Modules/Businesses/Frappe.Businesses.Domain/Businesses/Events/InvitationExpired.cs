using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.owner_invitation.expired")]
internal sealed record InvitationExpired(
    BusinessId BusinessId,
    OwnerInvitationId InvitationId,
    DateTimeOffset ExpiredAt
) : IDomainEvent;
