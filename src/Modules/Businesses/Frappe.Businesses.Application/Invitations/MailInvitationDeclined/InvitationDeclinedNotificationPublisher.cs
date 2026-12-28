using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Businesses.Application.Invitations.MailInvitationDeclined;

internal sealed class InvitationDeclinedNotificationPublisher
    : IPublisher<InvitationDeclined, InvitationDeclinedNotification>
{
    public InvitationDeclinedNotification Map(InvitationDeclined domainEvent) => new(domainEvent.InvitationId.Value);
}
