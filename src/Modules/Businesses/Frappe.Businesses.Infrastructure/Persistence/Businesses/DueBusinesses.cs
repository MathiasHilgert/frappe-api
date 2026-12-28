using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

/// <summary>
/// Each part follows an index that holds only what may be due, so it costs the same however many businesses there are. The
/// closures that were reminded are looked at again until their week ends, which are few.
/// </summary>
internal sealed class DueBusinesses(BusinessesDbContext context) : IDueBusinesses
{
    /// <summary>What one tick starts at most of each part. The next one goes on.</summary>
    private const int Batch = 500;

    public async Task<IReadOnlyList<BusinessId>> ListAsync(DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var (forgotten, reminded) = (asOf - OwnerInvitation.Kept, asOf + BusinessLife.RemindedBefore);
        var found = await context
            .Database.SqlQuery<Guid>(
                $"""
                (SELECT business_id AS "Value" FROM businesses.owner_invitations
                 WHERE ended_at IS NULL AND expires_at <= {asOf} ORDER BY expires_at LIMIT {Batch})
                UNION
                (SELECT business_id FROM businesses.owner_invitations
                 WHERE ended_at IS NULL AND refused_at IS NOT NULL AND refused_at <= {asOf} ORDER BY refused_at LIMIT {Batch})
                UNION
                (SELECT business_id FROM businesses.owner_invitations
                 WHERE ended_at IS NOT NULL AND ended_at <= {forgotten} ORDER BY ended_at LIMIT {Batch})
                UNION
                (SELECT id FROM businesses.businesses
                 WHERE transfer_offer_expires_at IS NOT NULL AND transfer_offer_expires_at <= {asOf}
                 ORDER BY transfer_offer_expires_at LIMIT {Batch})
                UNION
                (SELECT id FROM businesses.businesses
                 WHERE closes_on IS NOT NULL AND archived_at IS NULL AND erased_at IS NULL
                   AND closing_reminded_at IS NULL AND closes_on <= {reminded}
                 ORDER BY closes_on LIMIT {Batch})
                UNION
                (SELECT id FROM businesses.businesses
                 WHERE closes_on IS NOT NULL AND archived_at IS NULL AND erased_at IS NULL
                   AND closes_on <= {asOf}
                 ORDER BY closes_on LIMIT {Batch})
                """
            )
            .ToListAsync(cancellationToken);
        return [.. found.Select(id => new BusinessId(id))];
    }
}
