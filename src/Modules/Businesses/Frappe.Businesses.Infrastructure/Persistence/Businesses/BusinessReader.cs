using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

/// <summary>
/// One statement: whether that person still owns it, its state, its profile and the names of its types are all of the same
/// moment.
/// </summary>
internal sealed class BusinessReader(BusinessesDbContext context, TimeProvider time) : IBusinessReader
{
    public async Task<StoredBusiness?> FindAsync(BusinessId id, PersonId owner, CancellationToken cancellationToken)
    {
        var found = await (
            from business in context.Businesses.AsNoTracking()
            join profile in context.Profiles.AsNoTracking() on business.Id equals profile.Id
            where
                business.Id == id
                && business.ArchivedAt == null
                && business.ErasedAt == null
                && business.Owners.Any(one => one.PersonId == owner)
            select new
            {
                business.PrimaryOwnerId,
                business.ClosedAt,
                business.ClosesOn,
                business.SuspendedAt,
                business.TransferOfferId,
                business.TransferOfferedTo,
                business.TransferOfferExpiresAt,
                Profile = profile,
                Types = context
                    .Types.Where(type => type.Id == profile.MainType || profile.OtherTypes.Contains(type.Id))
                    .Select(type => new { type.Id, type.Name })
                    .ToList(),
            }
        ).SingleOrDefaultAsync(cancellationToken);
        if (found is null)
            return null;

        // One that is over is not there, whether or not the job has passed.
        var offer = OwnershipTransferOffer.Of(
            found.TransferOfferId,
            found.TransferOfferedTo,
            found.TransferOfferExpiresAt
        );
        if (offer?.WaitsAt(time.GetUtcNow()) is false)
            offer = null;

        return new(
            new(found.ClosedAt, found.ClosesOn, found.SuspendedAt, ArchivedAt: null, ErasedAt: null),
            found.PrimaryOwnerId == owner ? OwnerRole.PrimaryOwner : OwnerRole.Owner,
            offer,
            offer?.PersonId == owner,
            found.Profile,
            found.Types.ToDictionary(type => type.Id.Value, type => type.Name, StringComparer.Ordinal)
        );
    }
}
