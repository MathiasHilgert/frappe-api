using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Invitations;

internal static class GoodInvitations
{
    /// <summary>
    /// The invitation of a link, when it may still be answered. A token nobody made is found out before any database is
    /// asked, and one that is good no more is the same as one that never was.
    /// </summary>
    public static async Task<StoredInvitation?> FindGoodAsync(
        this IInvitationReader invitations,
        IInvitationLinks links,
        InvitationToken token,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        if (links.Read(token.Value) is not { } link)
            return null;

        var found = await invitations.FindAsync(link.InvitationId, cancellationToken);
        return found is not null && found.IsGoodFor(link.Number, now) ? found : null;
    }
}
