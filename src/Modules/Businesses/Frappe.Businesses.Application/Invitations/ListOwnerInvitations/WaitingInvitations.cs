using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

/// <summary>The primary owner of a business and the invitations that wait, as they are stored.</summary>
internal sealed record WaitingInvitations(PersonId? PrimaryOwnerId, IReadOnlyList<OwnerInvitation> Invitations);
