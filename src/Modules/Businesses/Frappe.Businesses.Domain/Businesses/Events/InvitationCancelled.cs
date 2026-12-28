using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record InvitationCancelled(
    BusinessId BusinessId,
    OwnerInvitationId InvitationId,
    DateTimeOffset CancelledAt
) : IDomainEvent;
