using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Countries;

/// <summary>The ISO 3166-1 code of a country in two capital letters: <c>AR</c>. The reviewed files say which exist.</summary>
internal readonly record struct CountryCode(string Value) : IValueObject<string>
{
    /// <summary>The code as it is stored, whatever case the caller wrote it in.</summary>
    public static CountryCode From(string text) => new(text.Trim().ToUpperInvariant());
}
