using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;

internal sealed class OwnershipTransferOfferedNotificationPublisher
    : IPublisher<OwnershipTransferOffered, OwnershipTransferOfferedNotification>
{
    public OwnershipTransferOfferedNotification Map(OwnershipTransferOffered domainEvent) =>
        new(domainEvent.OfferId.Value, domainEvent.OfferedBy.Value, domainEvent.PersonId.Value);
}
