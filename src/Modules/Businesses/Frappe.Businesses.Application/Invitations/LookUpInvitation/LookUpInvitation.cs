using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.LookUpInvitation;

/// <summary>Whoever has the link sees what they were invited to, before they sign in or register.</summary>
[Public]
internal sealed record LookUpInvitation(InvitationToken Token) : IQuery<Result<InvitationDetails>>;
