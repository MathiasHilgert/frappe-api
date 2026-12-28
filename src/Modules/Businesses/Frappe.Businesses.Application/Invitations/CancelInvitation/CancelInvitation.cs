using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.CancelInvitation;

/// <summary>The primary owner takes an invitation back. Its link is good no more, and nobody is told.</summary>
[Permission(BusinessPermissions.InviteOwners)]
internal sealed record CancelInvitation(OwnerInvitationId InvitationId) : ICommand<Result>;
