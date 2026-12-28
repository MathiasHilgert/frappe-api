using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;

internal sealed class OwnershipTransferDeclinedNotificationPublisher
    : IPublisher<OwnershipTransferDeclined, OwnershipTransferDeclinedNotification>
{
    public OwnershipTransferDeclinedNotification Map(OwnershipTransferDeclined domainEvent) =>
        new(domainEvent.OfferedBy.Value, domainEvent.PersonId.Value);
}
