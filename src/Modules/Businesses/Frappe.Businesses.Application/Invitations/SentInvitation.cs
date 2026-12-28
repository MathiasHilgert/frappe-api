namespace Frappe.Businesses.Application.Invitations;

/// <summary>An invitation that was sent. Whoever sent it is never told whether the address has an account.</summary>
/// <param name="Id">What names it, to send it again or to cancel it.</param>
/// <param name="ExpiresAt">Until when its link is good.</param>
internal sealed record SentInvitation(Guid Id, DateTimeOffset ExpiresAt);
