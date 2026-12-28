using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.InviteOwner;

/// <summary>The primary owner invites whoever reads an address to be an owner, so they are asked who they are again.</summary>
[Permission(BusinessPermissions.InviteOwners), StepUp]
internal sealed record InviteOwner(InvitedEmail Email) : ICommand<Result<SentInvitation>>;
