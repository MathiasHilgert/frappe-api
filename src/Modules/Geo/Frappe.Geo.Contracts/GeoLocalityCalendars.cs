namespace Frappe.Geo.Contracts;

/// <summary>The calendars that count in a locality.</summary>
/// <param name="Locality">The code of the locality.</param>
/// <param name="Calendars">The codes of the places that keep them, the country first.</param>
public sealed record GeoLocalityCalendars(string Locality, IReadOnlyList<string> Calendars);
