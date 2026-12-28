using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.AcceptInvitation;

/// <summary>Whoever was invited becomes an owner, inside the business of the invitation.</summary>
[Self]
internal sealed record AcceptInvitation(OwnerInvitationId InvitationId) : ICommand<Result>;
