using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;

/// <summary>Tells an owner that the business is offered to them.</summary>
[InternalMessage("notification.ownership_transfer_offered")]
internal sealed record OwnershipTransferOfferedNotification(Guid OfferId, Guid OfferedBy, Guid PersonId)
    : INotification;
