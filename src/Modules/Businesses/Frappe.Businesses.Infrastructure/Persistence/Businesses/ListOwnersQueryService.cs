using Frappe.Businesses.Application.Owners.ListOwners;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class ListOwnersQueryService(BusinessesDbContext context) : IListOwnersQueryService
{
    public async Task<IReadOnlyList<StoredOwner>> ListAsync(BusinessId id, CancellationToken cancellationToken) =>
        await (
            from business in context.Businesses.AsNoTracking()
            where business.Id == id
            from owner in business.Owners
            select new StoredOwner(
                owner.PersonId,
                business.PrimaryOwnerId == owner.PersonId ? OwnerRole.PrimaryOwner : OwnerRole.Owner,
                owner.Since
            )
        ).ToListAsync(cancellationToken);
}
