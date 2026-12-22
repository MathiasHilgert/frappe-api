using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Places;

/// <summary>What a place is: a country, or one of the levels its country divides itself in.</summary>
/// <param name="Code"><c>country</c>, or the code of the level, which filters a list of divisions.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record PlaceKind(string Code, string Name)
{
    private const string CountryCode = "country";

    /// <summary>The kind of the one place that is no division.</summary>
    public static PlaceKind Country(Locale locale) =>
        new(CountryCode, Texts.Of(PlaceTexts.ResourceManager, locale).Get(nameof(PlaceTexts.Country)));
}
