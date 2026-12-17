using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Divisions;

/// <summary>
/// The country, a hyphen and the code its government gives the division: <c>AR-14</c>. It is permanent: other
/// modules store it.
/// </summary>
internal readonly record struct DivisionCode(string Value) : IValueObject<string>
{
    /// <summary>The code as it is stored, whatever case the caller wrote it in.</summary>
    public static DivisionCode From(string text) => new(text.Trim().ToUpperInvariant());
}
