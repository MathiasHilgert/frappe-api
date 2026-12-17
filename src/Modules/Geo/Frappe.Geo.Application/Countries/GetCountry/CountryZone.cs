namespace Frappe.Geo.Application.Countries.GetCountry;

/// <summary>A time zone a country uses.</summary>
/// <param name="Id">Its IANA name.</param>
/// <param name="IsDefault">What the country uses where a division names no other.</param>
internal sealed record CountryZone(string Id, bool IsDefault);
