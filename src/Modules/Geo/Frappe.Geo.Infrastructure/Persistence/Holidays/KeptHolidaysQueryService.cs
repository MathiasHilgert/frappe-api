using Frappe.Geo.Application.Holidays;
using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class KeptHolidaysQueryService(GeoDbContext context, ICurrentLocale current) : IKeptHolidaysQueryService
{
    public async Task<IReadOnlyList<GeoLocalityCalendars>> CalendarsOfAsync(
        IReadOnlyList<LocalityCode> localities,
        CancellationToken cancellationToken
    )
    {
        // No country has sixteen levels: a climb that goes further is a loop in the data.
        string[] codes = [.. localities.Select(locality => locality.Value)];
        var climbed = await context
            .Database.SqlQuery<ClimbedLocality>(
                $"""
                WITH RECURSIVE climb AS (
                    SELECT locality.id AS locality, locality.country, locality.government, division.id AS division,
                           division.parent, 0 AS level
                    FROM geo.localities AS locality
                    JOIN geo.divisions AS division ON division.id = locality.division
                    WHERE locality.id = ANY ({codes})
                    UNION ALL
                    SELECT climb.locality, climb.country, climb.government, division.id, division.parent, climb.level + 1
                    FROM climb
                    JOIN geo.divisions AS division ON division.id = climb.parent
                    WHERE climb.level < 16)
                SELECT DISTINCT ON (locality) locality, country, division AS widest, government
                FROM climb
                ORDER BY locality, level DESC
                """
            )
            .ToListAsync(cancellationToken);
        return
        [
            .. climbed.Select(one => new GeoLocalityCalendars(
                one.Locality,
                [.. new[] { one.Country, one.Widest, one.Government }.OfType<string>().Distinct(StringComparer.Ordinal)]
            )),
        ];
    }

    public async Task<IReadOnlyList<GeoKeptHoliday>> ListAsync(
        IReadOnlyList<string> places,
        HolidaySpan span,
        CancellationToken cancellationToken
    )
    {
        var rows = await (
            from holiday in context.Holidays.AsNoTracking()
            join calendar in context.HolidayCalendars.AsNoTracking() on holiday.Calendar equals calendar.Id
            join category in context.HolidayCategories.AsNoTracking()
                on new { calendar.Country, Code = holiday.Category } equals new { category.Country, category.Code }
            where holiday.Date >= span.First && holiday.Date <= span.Last && places.Contains(calendar.Place)
            select new
            {
                calendar.Place,
                holiday.Key,
                holiday.Date,
                holiday.Name,
                category.IsDayOff,
                category.IsCommercial,
                holiday.Community,
            }
        ).ToListAsync(cancellationToken);
        return
        [
            .. rows.OrderBy(row => row.Date)
                .ThenBy(row => row.Key, StringComparer.Ordinal)
                .Select(row => new GeoKeptHoliday(
                    row.Place,
                    row.Key,
                    row.Date,
                    row.Name.For(current.Reader, current.Locale),
                    row.IsDayOff,
                    row.IsCommercial,
                    row.Community
                )),
        ];
    }

    public async Task<IReadOnlyList<GeoCalendar>> LoadedAsync(
        IReadOnlyList<string> places,
        HolidaySpan span,
        CancellationToken cancellationToken
    ) =>
        await context
            .HolidayCalendars.AsNoTracking()
            .Where(calendar =>
                !calendar.IsRetired
                && calendar.Year >= span.First.Year
                && calendar.Year <= span.Last.Year
                && places.Contains(calendar.Place)
            )
            .Select(calendar => new GeoCalendar(calendar.Place, calendar.Year))
            .ToListAsync(cancellationToken);
}
