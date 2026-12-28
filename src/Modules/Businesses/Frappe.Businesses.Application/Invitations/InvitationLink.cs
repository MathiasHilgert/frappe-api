using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>Which invitation a link is of, and which of the times it was sent.</summary>
internal sealed record InvitationLink(OwnerInvitationId InvitationId, int Number);
