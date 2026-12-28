using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Invitations.ListMyInvitations;

internal interface IListMyInvitationsQueryService
{
    /// <summary>
    /// At most <paramref name="take"/> of the ones an address may still answer, the newest first, after the one of the last
    /// page.
    /// </summary>
    Task<IReadOnlyList<WaitingInvitation>> ListAsync(
        InvitedEmail email,
        DateTimeOffset now,
        OwnerInvitationId? after,
        int take,
        CancellationToken cancellationToken
    );
}
