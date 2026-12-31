using Frappe.Businesses.Application.Owners.ListOwnerIds;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class ListOwnerIdsQueryService(BusinessesDbContext context) : IListOwnerIdsQueryService
{
    public async Task<IReadOnlyList<PersonId>> ListAsync(BusinessId id, CancellationToken cancellationToken) =>
        await (
            from business in context.Businesses.AsNoTracking()
            where business.Id == id
            from owner in business.Owners
            orderby business.PrimaryOwnerId == owner.PersonId descending, owner.Since
            select owner.PersonId
        ).ToListAsync(cancellationToken);
}
