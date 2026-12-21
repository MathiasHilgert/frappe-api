using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

internal interface IListHolidaysQueryService
{
    /// <summary>The name of a country, or nothing when the catalogue does not have it.</summary>
    Task<LocalizedText?> CountryNameAsync(CountryCode country, CancellationToken cancellationToken);

    /// <summary>The divisions among these places of a country, each as a place to show.</summary>
    Task<IReadOnlyList<PlaceReference>> DivisionsAsync(
        CountryCode country,
        IReadOnlyList<string> places,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// The places whose calendars apply to a division, the country first: the widest division above it, and itself
    /// when it is of the level that governs localities. None when the division is not of the country.
    /// </summary>
    Task<IReadOnlyList<string>?> PlacesOfAsync(
        CountryCode country,
        DivisionCode division,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// The places whose calendars apply to a locality, the country first: the widest division above the one it is
    /// in, and the division that governs it. None when the locality is not of the country.
    /// </summary>
    Task<IReadOnlyList<string>?> PlacesOfAsync(
        CountryCode country,
        LocalityCode locality,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<CalendarRow>> CalendarsAsync(
        IReadOnlyList<string> places,
        IReadOnlyList<int> years,
        CancellationToken cancellationToken
    );

    Task<IReadOnlyList<HolidayRow>> HolidaysAsync(
        IReadOnlyList<string> places,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    );
}
