using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

internal interface IListOwnerInvitationsQueryService
{
    /// <summary>None when there is no such business.</summary>
    Task<WaitingInvitations?> ListAsync(BusinessId id, DateTimeOffset now, CancellationToken cancellationToken);
}
