namespace Frappe.Businesses.Application.Invitations.LookUpInvitation;

/// <summary>An invitation, for whoever has its link.</summary>
/// <param name="Id">What names it, to answer it once they are signed in.</param>
/// <param name="Business">What they were invited to.</param>
/// <param name="InvitedBy">The name of whoever invited them.</param>
/// <param name="Email">The address it is of. Only an account with it accepts.</param>
/// <param name="ExpiresAt">Until when it may be answered.</param>
/// <param name="NeedsAccount">Whether that address has no account: they register with this same link, and no code.</param>
internal sealed record InvitationDetails(
    Guid Id,
    InvitedBusiness Business,
    string? InvitedBy,
    string Email,
    DateTimeOffset ExpiresAt,
    bool NeedsAccount
)
{
    /// <summary>Which one, and nothing of the person: this is what a log would keep.</summary>
    public override string ToString() => $"{nameof(InvitationDetails)} {Id:D}";
}
