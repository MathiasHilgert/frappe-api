namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>Everything the reviewed files say, read and checked against itself.</summary>
internal sealed record CatalogueContent(
    IReadOnlyDictionary<string, CurrencyFile> Currencies,
    IReadOnlyDictionary<string, LanguageFile> Languages,
    IReadOnlyDictionary<string, CountryFile> Countries,
    IReadOnlyDictionary<string, IReadOnlyList<DivisionLine>> Divisions,
    IReadOnlyDictionary<string, IReadOnlyList<LocalityLine>> Localities,
    IReadOnlyDictionary<string, HolidaysFile> Holidays
);
