using Frappe.Geo.Application.Divisions.GetDivision;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

internal sealed class GetDivisionQueryService(GeoDbContext context) : IGetDivisionQueryService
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

        var above = await DivisionChains.ReadAsync(
            context,
            division.Parent is { } parent ? [parent] : [],
            cancellationToken
        );
        return new(
            division.Id.Value,
            division.Country.Value,
            division.Kind,
            division.Name,
            above.Find(division.Parent),
            above.From(division.Parent),
            division.TimeZone,
            division.IsRetired
        );
    }
}
