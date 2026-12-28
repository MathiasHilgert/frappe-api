using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferred;

/// <summary>Tells one of the two that the business passed from one to the other.</summary>
/// <param name="PersonId">Who reads it: one of the other two.</param>
/// <param name="PreviousOwnerId">Whoever was the primary owner.</param>
/// <param name="PrimaryOwnerId">Whoever is now.</param>
[InternalMessage("notification.ownership_transferred")]
internal sealed record OwnershipTransferredNotification(Guid PersonId, Guid PreviousOwnerId, Guid PrimaryOwnerId)
    : INotification;
