using Frappe.Businesses.Application.Invitations;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// The secret of the link of each invitation. It is worked out from what is stored and a key of the platform, so nothing
/// that is kept opens a business, and the mail can be written again as it was.
/// </summary>
internal interface IInvitationLinks
{
    string TokenOf(InvitationLink link);

    /// <summary>The link a token is of; <see langword="null"/> when nobody here made it. It asks no database.</summary>
    InvitationLink? Read(string token);
}
