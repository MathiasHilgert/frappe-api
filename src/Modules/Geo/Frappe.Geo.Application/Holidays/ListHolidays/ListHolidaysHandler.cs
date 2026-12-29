using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

internal sealed class ListHolidaysHandler(IListHolidaysQueryService holidays, ICurrentLocale current)
    : IQueryHandler<ListHolidays, Result<HolidayList>>
{
    public async ValueTask<Result<HolidayList>> Handle(ListHolidays query, CancellationToken cancellationToken)
    {
        var country = await holidays.CountryNameAsync(query.Country, cancellationToken);
        if (country is null)
            return CountryErrors.NotFound(query.Country);

        var asked = await PlacesAsync(query, cancellationToken);
        if (asked.IsFailure)
            return asked.Error;

        var places = asked.Value;
        int[] years = [.. Enumerable.Range(query.From.Year, query.To.Year - query.From.Year + 1)];
        var locale = current.Locale;

        // Every place is named once, here: a holiday, a calendar and a gap each come with the place to show.
        var named = (await holidays.DivisionsAsync(places, cancellationToken)).ToDictionary(
            division => division.Code,
            StringComparer.Ordinal
        );
        named[query.Country.Value] = new(query.Country.Value, country.For(locale), PlaceKind.Country(locale));

        var calendars = await holidays.CalendarsAsync(places, years, cancellationToken);
        var rows = await holidays.HolidaysAsync(places, query.From, query.To, cancellationToken);
        var missing = places
            .SelectMany(place => years.Select(year => (Place: place, Year: year)))
            .Where(gap =>
                !calendars.Any(calendar =>
                    calendar.Year == gap.Year && string.Equals(calendar.Place, gap.Place, StringComparison.Ordinal)
                )
            )
            .Select(gap => new CalendarGap(named[gap.Place], gap.Year));
        var items = rows.OrderBy(row => row.Date)
            .ThenBy(row => row.Key, StringComparer.Ordinal)
            .Select(row => new HolidayItem(
                row.Key,
                named[row.Place],
                row.Date,
                row.OriginalDate,
                row.Name.For(locale),
                new(row.Category, row.CategoryName.For(locale)),
                row.IsDayOff,
                row.IsCommercial,
                row.Community is { } community ? new(community, row.CommunityName!.For(locale)) : null,
                row.IsProvisional
            ));
        var listed = calendars.Select(calendar => new CalendarItem(
            named[calendar.Place],
            calendar.Year,
            calendar.Status,
            calendar.Source,
            calendar.CheckedAt
        ));
        return new HolidayList([.. items], [.. listed], [.. missing]);
    }

    /// <summary>The places whose calendars answer the query: the country, and those above the place it names.</summary>
    private async ValueTask<Result<IReadOnlyList<string>>> PlacesAsync(
        ListHolidays query,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<string>? places = [query.Country.Value];
        if (query.Division is { } division)
        {
            places = await holidays.PlacesOfAsync(query.Country, division, cancellationToken);
            if (places is null)
                return DivisionErrors.NotFoundAs("division");
        }
        else if (query.Locality is { } locality)
        {
            places = await holidays.PlacesOfAsync(query.Country, locality, cancellationToken);
            if (places is null)
                return LocalityErrors.NotFoundAs("locality");
        }

        return Result.Of(places);
    }
}
