using Frappe.Geo.Application.Divisions.GetDivision;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

internal sealed class GetDivisionQueryService(GeoDbContext context, ICurrentLocale current) : IGetDivisionQueryService
{
    public async Task<DivisionDetails?> GetAsync(
        CountryCode? country,
        DivisionCode code,
        CancellationToken cancellationToken
    )
    {
        var division = await context
            .Divisions.AsNoTracking()
            .Where(division => division.Id == code && (country == null || division.Country == country))
            .Select(division => new
            {
                division.Id,
                division.Country,
                division.Kind,
                division.Name,
                division.Parent,
                division.TimeZone,
                division.IsRetired,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (division is null)
            return null;

        var kinds = await KindNames.ReadAsync(context, current, division.Country, cancellationToken);
        var above = await DivisionChains.ReadAsync(
            context,
            kinds,
            division.Parent is { } parent ? [parent] : [],
            cancellationToken
        );
        return new(
            division.Id.Value,
            division.Country.Value,
            kinds.Of(division.Kind),
            division.Name,
            above.Find(division.Parent),
            above.From(division.Parent),
            division.TimeZone,
            division.IsRetired
        );
    }
}
