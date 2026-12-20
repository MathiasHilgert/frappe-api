using Frappe.Geo.Application.Countries.ListCountries;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class ListCountriesQueryService(GeoDbContext context) : IListCountriesQueryService
{
    public async Task<IReadOnlyList<CountryName>> ListAsync(CancellationToken cancellationToken) =>
        await context
            .Countries.AsNoTracking()
            .Where(country => !country.IsRetired)
            .Select(country => new CountryName(country.Id.Value, country.Name))
            .ToListAsync(cancellationToken);
}
