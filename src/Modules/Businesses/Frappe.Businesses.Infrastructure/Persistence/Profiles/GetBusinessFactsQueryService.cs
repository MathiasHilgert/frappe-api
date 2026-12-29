using Frappe.Businesses.Application.Businesses.GetBusinessFacts;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

internal sealed class GetBusinessFactsQueryService(BusinessesDbContext context) : IGetBusinessFactsQueryService
{
    public Task<StoredFacts?> FindAsync(BusinessId id, CancellationToken cancellationToken) =>
        (
            from business in context.Businesses.AsNoTracking()
            join profile in context.Profiles.AsNoTracking() on business.Id equals profile.Id
            where business.Id == id && business.ArchivedAt == null && business.ErasedAt == null
            select new StoredFacts(
                new(business.ClosedAt, business.ClosesOn, business.SuspendedAt, business.ArchivedAt, business.ErasedAt),
                profile
            )
        ).SingleOrDefaultAsync(cancellationToken);
}
