using Frappe.Geo.Application.Holidays.ListHolidays;
using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class ListHolidaysQueryService(GeoDbContext context, ICurrentLocale current) : IListHolidaysQueryService
{
    /// <summary>No country has this many levels: a climb that goes further is a loop in the data.</summary>
    private const int DeepestLevel = 16;

    public Task<LocalizedText?> CountryNameAsync(CountryCode country, CancellationToken cancellationToken) =>
        context
            .Countries.AsNoTracking()
            .Where(one => one.Id == country)
            .Select(one => (LocalizedText?)one.Name)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PlaceReference>> DivisionsAsync(
        IReadOnlyList<string> places,
        CancellationToken cancellationToken
    )
    {
        // A place that is no division, as the country, is just not among them.
        DivisionCode[] codes = [.. places.Select(DivisionCode.From)];
        var found = await (
            from division in context.Divisions.AsNoTracking()
            join kind in context.DivisionKinds.AsNoTracking()
                on new { division.Country, Code = division.Kind } equals new { kind.Country, kind.Code }
            where codes.Contains(division.Id)
            select new
            {
                division.Id,
                division.Name,
                division.Kind,
                KindName = kind.Name,
            }
        ).ToListAsync(cancellationToken);
        return
        [
            .. found.Select(division => new PlaceReference(
                division.Id.Value,
                division.Name,
                new(division.Kind, division.KindName.For(current.Reader, current.Locale))
            )),
        ];
    }

    public async Task<IReadOnlyList<string>?> PlacesOfAsync(
        CountryCode country,
        DivisionCode division,
        CancellationToken cancellationToken
    )
    {
        var place = await context
            .Divisions.AsNoTracking()
            .Where(one => one.Id == division && one.Country == country)
            .Select(one => new { one.Id, one.Kind })
            .FirstOrDefaultAsync(cancellationToken);
        if (place is null)
            return null;

        // A local government is a division of the level localities name as theirs, whether or not any names it.
        var governs = await context
            .Divisions.AsNoTracking()
            .AnyAsync(
                one =>
                    one.Country == country
                    && one.Kind == place.Kind
                    && context.Localities.AsNoTracking().Any(locality => locality.Government == one.Id),
                cancellationToken
            );
        return await PlacesAsync(country, place.Id, governs ? place.Id : null, cancellationToken);
    }

    public async Task<IReadOnlyList<string>?> PlacesOfAsync(
        CountryCode country,
        LocalityCode locality,
        CancellationToken cancellationToken
    )
    {
        var place = await context
            .Localities.AsNoTracking()
            .Where(one => one.Id == locality && one.Country == country)
            .Select(one => new { one.Division, one.Government })
            .FirstOrDefaultAsync(cancellationToken);
        return place is null ? null : await PlacesAsync(country, place.Division, place.Government, cancellationToken);
    }

    public async Task<IReadOnlyList<CalendarRow>> CalendarsAsync(
        IReadOnlyList<string> places,
        IReadOnlyList<int> years,
        CancellationToken cancellationToken
    )
    {
        var rows = await context
            .HolidayCalendars.AsNoTracking()
            .Where(calendar => !calendar.IsRetired && years.Contains(calendar.Year) && places.Contains(calendar.Place))
            .Select(calendar => new
            {
                calendar.Place,
                calendar.Year,
                calendar.Status,
                calendar.Source,
                calendar.CheckedAt,
            })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.OrderBy(row => row.Year)
                .ThenBy(row => row.Place, StringComparer.Ordinal)
                .Select(row => new CalendarRow(row.Place, row.Year, row.Status, row.Source, row.CheckedAt)),
        ];
    }

    public async Task<IReadOnlyList<HolidayRow>> HolidaysAsync(
        IReadOnlyList<string> places,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    ) =>
        await (
            from holiday in context.Holidays.AsNoTracking()
            join calendar in context.HolidayCalendars.AsNoTracking() on holiday.Calendar equals calendar.Id
            join category in context.HolidayCategories.AsNoTracking()
                on new { calendar.Country, Code = holiday.Category } equals new { category.Country, category.Code }
            where holiday.Date >= first && holiday.Date <= last && places.Contains(calendar.Place)
            select new HolidayRow(
                holiday.Key,
                calendar.Place,
                holiday.Date,
                holiday.OriginalDate,
                holiday.Name,
                holiday.Category,
                category.Name,
                category.IsDayOff,
                category.IsCommercial,
                holiday.Community,
                holiday.CommunityName,
                holiday.IsProvisional
            )
        ).ToListAsync(cancellationToken);

    /// <summary>
    /// The country, the widest division above <paramref name="division"/>, which keeps its own calendar (a
    /// province), and the local government, when there is one and it is not that same division.
    /// </summary>
    private async Task<IReadOnlyList<string>> PlacesAsync(
        CountryCode country,
        DivisionCode division,
        DivisionCode? government,
        CancellationToken cancellationToken
    )
    {
        // The loader refuses a division that hangs from itself; the bound is for rows that got there another way.
        var widest = division;
        var parent = await ParentAsync(division, cancellationToken);
        for (var level = 0; parent is { } above && level < DeepestLevel; level++)
        {
            widest = above;
            parent = await ParentAsync(above, cancellationToken);
        }

        List<string> places = [country.Value, widest.Value];
        if (government is { } local && local != widest)
            places.Add(local.Value);

        return places;
    }

    private Task<DivisionCode?> ParentAsync(DivisionCode division, CancellationToken cancellationToken) =>
        context
            .Divisions.AsNoTracking()
            .Where(one => one.Id == division)
            .Select(one => one.Parent)
            .FirstOrDefaultAsync(cancellationToken);
}
