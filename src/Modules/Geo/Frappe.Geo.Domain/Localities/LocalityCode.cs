using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Localities;

/// <summary>
/// The country, a hyphen and the code its government gives the city or town: <c>AR-14014010</c>. It is permanent:
/// other modules store it. No division listed with it has the same code.
/// </summary>
internal readonly record struct LocalityCode(string Value) : IValueObject<string>
{
    /// <summary>The code as it is stored, whatever case the caller wrote it in.</summary>
    public static LocalityCode From(string text) => new(text.Trim().ToUpperInvariant());
}
