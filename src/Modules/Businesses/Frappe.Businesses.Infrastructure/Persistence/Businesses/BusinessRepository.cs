using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class BusinessRepository(BusinessesDbContext context) : IBusinessRepository
{
    public void Add(Business business) => context.Businesses.Add(business);

    public void Keep(OwnershipTransfer transfer) => context.OwnershipTransfers.Add(transfer);

    public Task<OwnershipTransfer?> FindTransferAsync(
        BusinessId id,
        PersonId from,
        DateTimeOffset since,
        DateTimeOffset until,
        CancellationToken cancellationToken
    ) =>
        context
            .OwnershipTransfers.Where(transfer =>
                transfer.BusinessId == id
                && transfer.FromPersonId == from
                && transfer.TransferredAt >= since
                && transfer.TransferredAt <= until
                && transfer.UndoneAt == null
            )
            .OrderByDescending(transfer => transfer.TransferredAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<BusinessId>> ListOfAsync(
        PersonId primaryOwner,
        CancellationToken cancellationToken
    ) =>
        await context
            .Businesses.Where(business =>
                business.PrimaryOwnerId == primaryOwner && business.ArchivedAt == null && business.ErasedAt == null
            )
            .OrderBy(business => business.Id)
            .Select(business => business.Id)
            .ToListAsync(cancellationToken);

#pragma warning disable RS0030 // None of the three is audited, and that the business was erased is.
    public async Task ForgetAsync(BusinessId id, CancellationToken cancellationToken)
    {
        await context.Cards.Where(card => card.BusinessId == id).ExecuteDeleteAsync(cancellationToken);
        await context
            .OwnershipTransfers.Where(transfer => transfer.BusinessId == id)
            .ExecuteDeleteAsync(cancellationToken);
        await context.CreationRequests.Where(request => request.BusinessId == id).ExecuteDeleteAsync(cancellationToken);
    }
#pragma warning restore RS0030

    // Three statements, one after another. In a single one the owners would be the ones there were before the wait: only
    // the row that is held is read again when its turn comes.
    public Task<Business?> HoldAsync(BusinessId id, CancellationToken cancellationToken) =>
        context
            .Businesses.FromSql($"SELECT * FROM businesses.businesses WHERE id = {id.Value} FOR UPDATE")
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);
}
