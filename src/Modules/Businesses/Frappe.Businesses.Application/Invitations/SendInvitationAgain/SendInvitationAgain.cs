using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.SendInvitationAgain;

/// <summary>Sends an invitation with another link, that lasts seven days more. The one before is good no more.</summary>
[Permission(BusinessPermissions.InviteOwners)]
internal sealed record SendInvitationAgain(OwnerInvitationId InvitationId) : ICommand<Result<SentInvitation>>;
