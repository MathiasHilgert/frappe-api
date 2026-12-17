using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Domain.Countries;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class GetCountryQueryService(GeoDbContext context) : IGetCountryQueryService
{
    public async Task<CountryProfile?> GetAsync(CountryCode code, CancellationToken cancellationToken)
    {
        var country = await context
            .Countries.AsNoTracking()
            .Where(one => one.Id == code)
            .Select(one => new { one.Name, one.IsRetired })
            .FirstOrDefaultAsync(cancellationToken);
        if (country is null)
            return null;

        var currencies = await context
            .CountryCurrencies.AsNoTracking()
            .Where(accepted => accepted.Country == code)
            .Join(
                context.Currencies.AsNoTracking(),
                accepted => accepted.Currency,
                currency => currency.Id,
                (accepted, currency) =>
                    new CountryProfile.Currency(currency.Id.Value, currency.Name, currency.Decimals, accepted.IsDefault)
            )
            .ToListAsync(cancellationToken);
        var zones = await context
            .CountryTimeZones.AsNoTracking()
            .Where(zone => zone.Country == code)
            .Select(zone => new CountryProfile.Zone(zone.Zone, zone.IsDefault))
            .ToListAsync(cancellationToken);
        var levels = await context
            .DivisionKinds.AsNoTracking()
            .Where(kind => kind.Country == code && !kind.IsRetired)
            .Select(kind => new CountryProfile.Level(kind.Code, kind.Name, kind.Level))
            .ToListAsync(cancellationToken);

        return new(code.Value, country.Name, country.IsRetired, currencies, zones, levels);
    }
}
