using Frappe.Geo.Application.Localities.GetLocality;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

internal sealed class GetLocalityQueryService(GeoDbContext context, ICurrentLocale current) : IGetLocalityQueryService
{
    public async Task<LocalityDetails?> GetAsync(
        CountryCode? country,
        LocalityCode code,
        CancellationToken cancellationToken
    )
    {
        var locality = await context
            .Localities.AsNoTracking()
            .Where(locality => locality.Id == code && (country == null || locality.Country == country))
            .Select(locality => new
            {
                locality.Id,
                locality.Country,
                locality.Name,
                locality.Division,
                locality.Government,
                locality.PartOf,
                locality.TimeZone,
                locality.Latitude,
                locality.Longitude,
                locality.IsRetired,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (locality is null)
            return null;

        var places = await LocalityPlaces.ReadAsync(
            context,
            current.Locale,
            [new(locality.Division, locality.Government, locality.PartOf)],
            cancellationToken
        );
        return new(
            locality.Id.Value,
            locality.Country.Value,
            locality.Name,
            places.Divisions.Find(locality.Division)!,
            places.Divisions.From(locality.Division),
            places.Divisions.Find(locality.Government),
            places.Whole(locality.PartOf),
            locality.TimeZone,
            (locality.Latitude, locality.Longitude) is ({ } latitude, { } longitude) ? new(latitude, longitude) : null,
            locality.IsRetired
        );
    }
}
