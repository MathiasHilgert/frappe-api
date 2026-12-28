using Frappe.Businesses.Application.Support.ShowBusiness;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

/// <summary>Somebody waits for it on the telephone and nobody else: it reads the business whole, and what is next to it.</summary>
internal sealed class ShowBusinessQueryService(BusinessesDbContext context) : IShowBusinessQueryService
{
    /// <summary>A business passes from one to another a few times in its life.</summary>
    private const int LastTransfers = 20;

    public async Task<BusinessFile?> FindAsync(BusinessId id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var business = await context
            .Businesses.AsNoTracking()
            .AsSplitQuery()
            .SingleOrDefaultAsync(one => one.Id == id, cancellationToken);
        if (business is null)
            return null;

        // An erased one has no card.
        var card = await context
            .Cards.AsNoTracking()
            .Where(card => card.BusinessId == id)
            .Select(card => new { Name = card.Name.Value, card.LogoUrl })
            .SingleOrDefaultAsync(cancellationToken);
        var transfers = await context
            .OwnershipTransfers.AsNoTracking()
            .Where(transfer => transfer.BusinessId == id)
            .OrderByDescending(transfer => transfer.TransferredAt)
            .Take(LastTransfers)
            .Select(transfer => new TransferFile(
                transfer.FromPersonId.Value,
                transfer.ToPersonId.Value,
                transfer.OfferedAt,
                transfer.TransferredAt,
                transfer.UndoneAt
            ))
            .ToListAsync(cancellationToken);
        return new(
            id.Value,
            card?.Name,
            business.Life.State,
            business.ClosedAt,
            business.ClosesOn,
            business.SuspendedAt,
            business.SuspensionReason,
            business.ArchivedAt,
            business.ErasedAt,
            [
                .. business
                    .Owners.OrderBy(owner => owner.Since)
                    .Select(owner => new OwnerFile(
                        owner.PersonId.Value,
                        owner.PersonId == business.PrimaryOwnerId,
                        owner.Since,
                        owner.InvitedAt
                    )),
            ],
            business.Invitations.Count(invitation => invitation.WaitsAt(now)),
            business.TransferOffer is { } offer && offer.WaitsAt(now) ? offer.PersonId.Value : null,
            transfers
        )
        {
            LogoUrl = business.Life.State is BusinessState.Open ? card?.LogoUrl : null,
        };
    }
}
