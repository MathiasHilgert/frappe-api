using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Places;
using Frappe.Geo.Contracts;

namespace Frappe.Branches.Application.Holidays;

/// <summary>
/// What Geo says of the holidays of some cities in a span: the ones of the country, and those of the places above each city that
/// keep their own.
/// </summary>
internal sealed class KeptHolidays(GeoHolidaysOfLocalities kept, DateOnly first, DateOnly last)
{
    /// <summary>The places and years with no calendar loaded, as <c>AR-14/2027</c>.</summary>
    public IReadOnlyList<string> Missing =>
        [
            .. kept
                .Localities.SelectMany(one => one.Calendars)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .SelectMany(
                    _ => Enumerable.Range(first.Year, last.Year - first.Year + 1),
                    (place, year) => (Place: place, Year: year)
                )
                .Where(gap => !IsLoaded(gap.Place, gap.Year))
                .Select(gap => $"{gap.Place}/{gap.Year}"),
        ];

    /// <summary>
    /// Whether somebody is asked for it: a day off, or one that people buy. One of a community is for its people.
    /// </summary>
    public static bool IsAsked(GeoKeptHoliday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return holiday.Community is null && (holiday.IsDayOff || holiday.IsCommercial);
    }

    public static Holiday Of(GeoKeptHoliday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return new(holiday.Calendar, holiday.Key, holiday.Date);
    }

    /// <summary>The ones of a city. None for one that was not asked for.</summary>
    public IEnumerable<GeoKeptHoliday> In(LocalityCode city)
    {
        var calendars = CalendarsOf(city);
        return kept.Holidays.Where(holiday => calendars.Contains(holiday.Calendar, StringComparer.Ordinal));
    }

    public bool IsKept(Holiday holiday) => kept.Holidays.Any(one => Of(one) == holiday);

    public bool IsKept(Holiday holiday, LocalityCode city) => In(city).Any(one => Of(one) == holiday);

    /// <summary>
    /// Whether the holidays of a calendar are not the ones of a city: it is not of its country, nor of a place above it. Of a city that was
    /// not asked for nobody can tell.
    /// </summary>
    public bool IsOfAnotherCity(LocalityCode city, string calendar) =>
        CalendarsOf(city) is { Count: > 0 } calendars && !calendars.Contains(calendar, StringComparer.Ordinal);

    /// <summary>
    /// Whether it can be told here that a holiday is kept or not: its day is in the span, and the calendar of its year is loaded. A
    /// calendar with no holidays left is known too.
    /// </summary>
    public bool Knows(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return first <= holiday.Day && holiday.Day <= last && IsLoaded(holiday.Calendar, holiday.Day.Year);
    }

    /// <summary>The day it is kept that same year, when it is another one.</summary>
    public DateOnly? OtherDayOf(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return kept
            .Holidays.Where(one => Of(one).Name == holiday.Name && one.Date.Year == holiday.Day.Year)
            .Select(one => (DateOnly?)one.Date)
            .FirstOrDefault();
    }

    private IReadOnlyList<string> CalendarsOf(LocalityCode city) =>
        kept.Localities.FirstOrDefault(one =>
            string.Equals(one.Locality, city.Value, StringComparison.Ordinal)
        )?.Calendars
        ?? [];

    private bool IsLoaded(string place, int year) => kept.Loaded.Contains(new GeoCalendar(place, year));
}
