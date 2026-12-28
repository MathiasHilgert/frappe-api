using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Owners.MailOwnerLeft;

internal sealed class OwnerLeftNotificationPublisher : IPublisher<OwnerLeft, OwnerLeftNotification>
{
    public OwnerLeftNotification Map(OwnerLeft domainEvent) => new(domainEvent.PersonId.Value);
}
