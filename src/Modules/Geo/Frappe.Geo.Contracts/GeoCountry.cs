namespace Frappe.Geo.Contracts;

/// <summary>A country, as other modules see it.</summary>
/// <param name="Code">Its ISO 3166-1 code, which is what a module stores.</param>
/// <param name="Name">Its name in the language of the work under way.</param>
/// <param name="DefaultTimeZone">The IANA time zone it uses where a division names no other.</param>
/// <param name="DefaultCurrency">The ISO 4217 code of the currency it uses by default.</param>
/// <param name="IsRetired">The platform no longer works there.</param>
public sealed record GeoCountry(
    string Code,
    string Name,
    string DefaultTimeZone,
    string DefaultCurrency,
    bool IsRetired
);
