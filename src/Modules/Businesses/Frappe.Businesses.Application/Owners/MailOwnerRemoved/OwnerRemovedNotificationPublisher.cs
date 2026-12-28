using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Owners.MailOwnerRemoved;

internal sealed class OwnerRemovedNotificationPublisher : IPublisher<OwnerRemoved, OwnerRemovedNotification>
{
    public OwnerRemovedNotification Map(OwnerRemoved domainEvent) =>
        new(domainEvent.PersonId.Value, domainEvent.RemovedBy.Value);
}
