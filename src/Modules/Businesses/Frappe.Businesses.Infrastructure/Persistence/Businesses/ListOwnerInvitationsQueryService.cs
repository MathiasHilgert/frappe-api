using Frappe.Businesses.Application.Invitations.ListOwnerInvitations;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class ListOwnerInvitationsQueryService(BusinessesDbContext context) : IListOwnerInvitationsQueryService
{
    public Task<WaitingInvitations?> ListAsync(
        BusinessId id,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) =>
        context
            .Businesses.AsNoTracking()
            .Where(business => business.Id == id)
            .Select(business => new WaitingInvitations(
                business.PrimaryOwnerId,
                business
                    .Invitations.Where(one => one.EndedAt == null && one.RefusedAt == null && one.ExpiresAt > now)
                    .OrderBy(one => one.ExpiresAt)
                    .ToList()
            ))
            .SingleOrDefaultAsync(cancellationToken);
}
