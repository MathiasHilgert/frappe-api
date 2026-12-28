using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.owner_invitation.declined")]
internal sealed record InvitationDeclined(
    BusinessId BusinessId,
    OwnerInvitationId InvitationId,
    DateTimeOffset DeclinedAt
) : IDomainEvent;
