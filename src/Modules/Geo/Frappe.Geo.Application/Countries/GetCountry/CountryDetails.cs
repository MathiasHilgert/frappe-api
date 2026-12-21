using Frappe.Geo.Application.Places;

namespace Frappe.Geo.Application.Countries.GetCountry;

/// <summary>A country and what a business needs to set itself up there.</summary>
/// <param name="Code">Its ISO 3166-1 code.</param>
/// <param name="Name">Its name in the language of the request.</param>
/// <param name="IsRetired">The platform no longer works there. Its code still answers, for whoever stored it.</param>
/// <param name="Currencies">The currencies accepted there, the default first.</param>
/// <param name="TimeZones">Its time zones, the default first.</param>
/// <param name="DivisionKinds">The levels it divides itself in, from the widest.</param>
internal sealed record CountryDetails(
    string Code,
    string Name,
    bool IsRetired,
    IReadOnlyList<AcceptedCurrency> Currencies,
    IReadOnlyList<CountryZone> TimeZones,
    IReadOnlyList<PlaceKind> DivisionKinds
);
