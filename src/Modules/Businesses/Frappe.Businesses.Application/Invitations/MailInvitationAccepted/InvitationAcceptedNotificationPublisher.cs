using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.MailInvitationAccepted;

internal sealed class InvitationAcceptedNotificationPublisher : IPublisher<OwnerJoined, InvitationAcceptedNotification>
{
    public InvitationAcceptedNotification Map(OwnerJoined domainEvent) => new(domainEvent.PersonId.Value);
}
