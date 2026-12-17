using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Countries.ListCountries;

/// <summary>A country with its name in every language, as it is stored.</summary>
internal sealed record CountryName(string Code, LocalizedText Name);
