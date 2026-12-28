using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

/// <summary>The mail with the link of an invitation. It says which of the times it was sent, and never the token.</summary>
[InternalMessage("notification.owner_invitation")]
internal sealed record OwnerInvitationNotification(Guid InvitationId, int Number) : INotification;
