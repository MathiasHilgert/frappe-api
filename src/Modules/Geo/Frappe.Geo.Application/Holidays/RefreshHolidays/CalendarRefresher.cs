using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.RefreshHolidays;

/// <summary>
/// Brings the calendar of one place and year, a country's or a division's, to what its sources say, inside a unit of
/// work that the caller opened after the official file was read.
/// </summary>
internal sealed class CalendarRefresher(IHolidayCalendarRepository calendars)
{
    /// <summary>How long the official source may stay silent before the run fails, so someone looks.</summary>
    public static readonly TimeSpan LongestSilence = TimeSpan.FromDays(2);

    public async ValueTask<Result<RefreshedCalendar>> RefreshAsync(
        HolidayBook book,
        DivisionCode? division,
        int year,
        OfficialFetch fetch,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(fetch);
        var id = HolidayCalendarId.Of(book.Country, division, year);
        var calendar = await calendars.GetAsync(id, cancellationToken);
        var isNew = calendar is null;
        if (calendar is null)
        {
            calendar = HolidayCalendar.Open(book.Country, division, year);
            calendars.Add(calendar);
        }

        if (isNew || fetch.Outcome is OfficialFetchOutcome.Published or OfficialFetchOutcome.NotPublished)
            calendar.SourceAnswered(at);

        RefreshedCalendar refreshed = new(
            fetch.Outcome == OfficialFetchOutcome.Unavailable && at - calendar.SourceAnsweredAt > LongestSilence
                ? calendar.SourceAnsweredAt
                : null
        );

        // A year once official stays so: a file that is gone or out of reach is a fault of the source, not a change
        // of the law. A year that never was official follows the rules meanwhile.
        if (fetch.File is null && calendar.SourceVersion is not null)
            return refreshed;

        OfficialEdition? official = null;
        if (fetch.File is { } file)
        {
            var reading = OfficialReading.Read(book, year, file);
            if (reading.IsFailure)
                return reading.Error;

            official = reading.Value;
        }

        var edition = CalendarComposer.Compose(book, year, official, division);
        var taken = calendar.Refresh(edition, book.Today(at), at);
        return taken.IsFailure ? taken.Error : refreshed;
    }

    /// <summary>
    /// Closes the calendars, from a year on, of the places that no rule and no correction names any more, in two
    /// steps: a calendar with holidays loses them, which announces each one as removed, and an empty one is deleted,
    /// so the place answers as one with no calendar again. A deleted aggregate announces nothing, hence the two.
    /// </summary>
    /// <returns>How many calendars were emptied and still wait to be deleted.</returns>
    public async ValueTask<Result<int>> RetireAsync(
        HolidayBook book,
        int year,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(book);
        var emptied = 0;
        foreach (var calendar in await calendars.ListFromAsync(book.Country, year, cancellationToken))
        {
            // The place decides, not the year: a year this run does not build is kept as it is.
            if (book.PlacesIn(calendar.Year).Contains(calendar.Division))
                continue;

            if (calendar.Holidays.Count == 0)
            {
                calendars.Remove(calendar);
                continue;
            }

            var taken = calendar.Refresh(CalendarEdition.Retired, book.Today(at), at);
            if (taken.IsFailure)
                return taken.Error;

            emptied++;
        }

        return emptied;
    }
}
