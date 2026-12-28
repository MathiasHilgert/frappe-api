using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

internal sealed class OwnerInvitedNotificationPublisher : IPublisher<OwnerInvited, OwnerInvitationNotification>
{
    public OwnerInvitationNotification Map(OwnerInvited domainEvent) => new(domainEvent.InvitationId.Value, Number: 1);
}
