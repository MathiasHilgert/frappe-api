using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Places;

/// <summary>What a place is: a country, or one of the levels its country divides itself in.</summary>
/// <param name="Code"><c>country</c>, or the code of the level, which filters a list of divisions.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record PlaceKind(string Code, string Name)
{
    private const string CountryCode = "country";

    private static readonly LocalizedText CountryName = LocalizedText
        .Create(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["de"] = "Land",
                ["en"] = "Country",
                ["es"] = "País",
                ["fr"] = "Pays",
                ["it"] = "Paese",
                ["pt"] = "País",
            }
        )
        .Value;

    /// <summary>The kind of the one place that is no division.</summary>
    public static PlaceKind Country(Locale locale) => new(CountryCode, CountryName.For(locale));
}
