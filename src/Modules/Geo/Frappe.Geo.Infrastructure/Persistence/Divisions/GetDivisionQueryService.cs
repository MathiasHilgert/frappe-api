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
        var division = await (
            from one in context.Divisions.AsNoTracking()
            join kind in context.DivisionKinds.AsNoTracking()
                on new { one.Country, Code = one.Kind } equals new { kind.Country, kind.Code }
            where one.Id == code && (country == null || one.Country == country)
            select new
            {
                one.Id,
                one.Country,
                one.Kind,
                KindName = kind.Name,
                one.Name,
                one.Parent,
                one.TimeZone,
                one.IsRetired,
            }
        ).FirstOrDefaultAsync(cancellationToken);
        if (division is null)
            return null;

        var above = await DivisionChains.ReadAsync(
            context,
            current.Locale,
            division.Parent is { } parent ? [parent] : [],
            cancellationToken
        );
        return new(
            division.Id.Value,
            division.Country.Value,
            new(division.Kind, division.KindName.For(current.Locale)),
            division.Name,
            above.Find(division.Parent),
            above.From(division.Parent),
            division.TimeZone,
            division.IsRetired
        );
    }
}
