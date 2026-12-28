using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.DeclineInvitation;

/// <summary>Whoever was invited says no from their account.</summary>
[Self]
internal sealed record DeclineInvitation(OwnerInvitationId InvitationId) : ICommand<Result>;
