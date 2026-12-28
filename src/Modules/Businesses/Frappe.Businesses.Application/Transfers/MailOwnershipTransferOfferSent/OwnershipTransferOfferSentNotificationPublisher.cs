using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;

internal sealed class OwnershipTransferOfferSentNotificationPublisher
    : IPublisher<OwnershipTransferOffered, OwnershipTransferOfferSentNotification>
{
    public OwnershipTransferOfferSentNotification Map(OwnershipTransferOffered domainEvent) =>
        new(domainEvent.OfferedBy.Value, domainEvent.PersonId.Value);
}
