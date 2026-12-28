using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;

/// <summary>Tells whoever offered the business that it was offered: it may not have been them.</summary>
[InternalMessage("notification.ownership_transfer_offer_sent")]
internal sealed record OwnershipTransferOfferSentNotification(Guid OfferId, Guid OfferedBy, Guid PersonId)
    : INotification;
