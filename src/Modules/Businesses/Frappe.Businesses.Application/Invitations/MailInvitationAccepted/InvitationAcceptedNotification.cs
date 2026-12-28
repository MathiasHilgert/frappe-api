using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Invitations.MailInvitationAccepted;

/// <summary>Tells the primary owner that somebody accepted, so an invitation they did not send does not go unseen.</summary>
[InternalMessage("notification.invitation_accepted")]
internal sealed record InvitationAcceptedNotification(Guid PersonId) : INotification;
