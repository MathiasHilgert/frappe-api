using Frappe.Geo.Application.Addresses;
using Frappe.Geo.Application.Ports;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Addresses;

internal sealed class AddressUsageCounter(GeoDbContext context) : IAddressUsage
{
    public async Task<int?> ReserveAsync(
        DateOnly day,
        AddressOperation operation,
        string provider,
        int cap,
        CancellationToken cancellationToken
    )
    {
        if (cap <= 0)
            return null;

        // One statement counts and checks: the row lock makes two replicas take turns, so the cap holds across them.
        var name = operation.ToString();
        var counts = await context
            .Database.SqlQuery<int>(
                $"""
                INSERT INTO geo.address_usage (day, operation, provider, count)
                VALUES ({day}, {name}, {provider}, 1)
                ON CONFLICT (day, operation, provider) DO UPDATE SET count = address_usage.count + 1
                WHERE address_usage.count < {cap}
                RETURNING count AS "Value"
                """
            )
            .ToListAsync(cancellationToken);
        return counts.Count == 0 ? null : counts[0];
    }
}
