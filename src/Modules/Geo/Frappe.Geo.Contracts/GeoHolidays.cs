namespace Frappe.Geo.Contracts;

/// <summary>The holidays of a span, and the places and years with no calendar loaded: unknown, not free of holidays.</summary>
/// <param name="Holidays">The holidays, by date.</param>
/// <param name="Missing">Each place and year without a calendar, written <c>AR-14/2027</c>.</param>
public sealed record GeoHolidays(IReadOnlyList<GeoHoliday> Holidays, IReadOnlyList<string> Missing);
