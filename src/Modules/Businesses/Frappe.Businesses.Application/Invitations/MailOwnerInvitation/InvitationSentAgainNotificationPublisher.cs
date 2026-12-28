using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

internal sealed class InvitationSentAgainNotificationPublisher
    : IPublisher<InvitationSentAgain, OwnerInvitationNotification>
{
    public OwnerInvitationNotification Map(InvitationSentAgain domainEvent) =>
        new(domainEvent.InvitationId.Value, domainEvent.Number);
}
