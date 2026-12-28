using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Invitations.MailInvitationDeclined;

/// <summary>Tells whoever invited that somebody said no.</summary>
[InternalMessage("notification.invitation_declined")]
internal sealed record InvitationDeclinedNotification(Guid InvitationId) : INotification;
