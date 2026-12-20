namespace Frappe.Geo.Application.Countries.GetCountry;

/// <summary>A level a country divides itself in.</summary>
/// <param name="Code">What <c>kind</c> holds in a division of this level.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record CountryLevel(string Code, string Name);
