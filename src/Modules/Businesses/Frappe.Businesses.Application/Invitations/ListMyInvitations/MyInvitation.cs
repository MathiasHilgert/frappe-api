namespace Frappe.Businesses.Application.Invitations.ListMyInvitations;

/// <summary>An invitation that waits for the caller.</summary>
/// <param name="Id">What names it, to accept it or to say no.</param>
/// <param name="Business">What they were invited to.</param>
/// <param name="ExpiresAt">Until when it may be answered.</param>
internal sealed record MyInvitation(Guid Id, InvitedBusiness Business, DateTimeOffset ExpiresAt);
