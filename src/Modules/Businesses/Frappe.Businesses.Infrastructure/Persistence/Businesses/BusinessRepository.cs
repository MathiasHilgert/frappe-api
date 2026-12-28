using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class BusinessRepository(BusinessesDbContext context) : IBusinessRepository
{
    public void Add(Business business) => context.Businesses.Add(business);

    public void Keep(OwnershipTransfer transfer) => context.OwnershipTransfers.Add(transfer);

    // Three statements, one after another. In a single one the owners would be the ones there were before the wait: only
    // the row that is held is read again when its turn comes.
    public Task<Business?> HoldAsync(BusinessId id, CancellationToken cancellationToken) =>
        context
            .Businesses.FromSql($"SELECT * FROM businesses.businesses WHERE id = {id.Value} FOR UPDATE")
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);
}
