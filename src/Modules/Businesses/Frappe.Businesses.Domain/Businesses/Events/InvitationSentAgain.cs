using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.owner_invitation.sent_again")]
internal sealed record InvitationSentAgain(
    BusinessId BusinessId,
    OwnerInvitationId InvitationId,
    int Number,
    DateTimeOffset SentAt
) : IDomainEvent;
