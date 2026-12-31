namespace Frappe.Geo.Contracts;

/// <summary>The holidays of a place in a year, once somebody loaded them. It may have none.</summary>
/// <param name="Place">The country or division that keeps it, by its code.</param>
/// <param name="Year">The year.</param>
public sealed record GeoCalendar(string Place, int Year);
