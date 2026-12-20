namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A country's file. Currencies and time zones list the default first; levels go from the widest.</summary>
internal sealed record CountryFile(
    Dictionary<string, string> Name,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<string> TimeZones,
    IReadOnlyList<DivisionKindFile> DivisionKinds
);
