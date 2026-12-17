using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Countries.GetCountry;

/// <summary>A country and what hangs from it, with every name in every language, as it is stored.</summary>
internal sealed record CountryProfile(
    string Code,
    LocalizedText Name,
    bool IsRetired,
    IReadOnlyList<CountryProfile.Currency> Currencies,
    IReadOnlyList<CountryProfile.Zone> TimeZones,
    IReadOnlyList<CountryProfile.Level> Levels
)
{
    internal sealed record Currency(string Code, LocalizedText Name, int Decimals, bool IsDefault);

    internal sealed record Zone(string Id, bool IsDefault);

    internal sealed record Level(string Code, LocalizedText Name, int Position);
}
