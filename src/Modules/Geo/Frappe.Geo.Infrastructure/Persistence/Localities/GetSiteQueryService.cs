using Frappe.Geo.Application.Localities.GetSite;
using Frappe.Geo.Domain.Localities;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

internal sealed class GetSiteQueryService(GeoDbContext context) : IGetSiteQueryService
{
    public async Task<Site?> FindAsync(LocalityCode locality, CancellationToken cancellationToken)
    {
        var found = await (
            from one in context.Localities.AsNoTracking()
            join country in context.Countries.AsNoTracking() on one.Country equals country.Id
            where one.Id == locality
            select new
            {
                one.Id,
                one.Name,
                one.Country,
                one.TimeZone,
                one.Latitude,
                one.Longitude,
                IsRetired = one.IsRetired || country.IsRetired,

                // The one GetCountry says first.
                Currency = context
                    .CountryCurrencies.AsNoTracking()
                    .Where(accepted => accepted.Country == one.Country)
                    .OrderByDescending(accepted => accepted.IsDefault)
                    .ThenBy(accepted => accepted.Currency)
                    .Select(accepted => accepted.Currency)
                    .First(),
            }
        ).SingleOrDefaultAsync(cancellationToken);
        if (found is null)
            return null;

        return new(
            found.Id.Value,
            found.Name,
            found.Country.Value,
            found.Currency.Value,
            found.TimeZone,
            (found.Latitude, found.Longitude) is ({ } latitude, { } longitude) ? new(latitude, longitude) : null,
            found.IsRetired
        );
    }
}
