namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

/// <summary>An invitation that waits for an answer.</summary>
/// <param name="Id">What names it, to send it again or to cancel it.</param>
/// <param name="Email">The address it was sent to.</param>
/// <param name="ExpiresAt">Until when its link is good.</param>
internal sealed record OpenInvitation(Guid Id, string Email, DateTimeOffset ExpiresAt);
