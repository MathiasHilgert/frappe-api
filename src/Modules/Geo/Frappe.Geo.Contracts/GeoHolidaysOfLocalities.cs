namespace Frappe.Geo.Contracts;

/// <summary>
/// The holidays of some localities. One of the country is there once, and not once for each locality.
/// </summary>
/// <param name="Holidays">The holidays of the span, by date.</param>
/// <param name="Localities">Which calendars count in each locality.</param>
/// <param name="Loaded">The calendars of the years of the span that are known. Of the others nobody can tell.</param>
public sealed record GeoHolidaysOfLocalities(
    IReadOnlyList<GeoKeptHoliday> Holidays,
    IReadOnlyList<GeoLocalityCalendars> Localities,
    IReadOnlyList<GeoCalendar> Loaded
);
