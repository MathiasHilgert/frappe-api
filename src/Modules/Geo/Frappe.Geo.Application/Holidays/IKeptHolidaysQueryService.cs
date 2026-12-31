using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.Application.Holidays;

/// <summary>
/// The holidays as other modules follow them. Each question is one statement, however many places it names.
/// </summary>
internal interface IKeptHolidaysQueryService
{
    /// <summary>
    /// The calendars that count in each locality: of its country, of the widest division above it, and of the one that
    /// governs it. One that never was is not in the answer.
    /// </summary>
    Task<IReadOnlyList<GeoLocalityCalendars>> CalendarsOfAsync(
        IReadOnlyList<LocalityCode> localities,
        CancellationToken cancellationToken
    );

    /// <summary>The holidays that these places list, by date.</summary>
    Task<IReadOnlyList<GeoKeptHoliday>> ListAsync(
        IReadOnlyList<string> places,
        HolidaySpan span,
        CancellationToken cancellationToken
    );

    /// <summary>The calendars of these places that are loaded, of the years of the span.</summary>
    Task<IReadOnlyList<GeoCalendar>> LoadedAsync(
        IReadOnlyList<string> places,
        HolidaySpan span,
        CancellationToken cancellationToken
    );
}
