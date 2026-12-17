using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Application.Localities.ListLocalities;

/// <summary>
/// What a list of localities is narrowed by. A division holds the localities in it, in any division below it, and
/// those it governs. The text is already folded, as the stored names are.
/// </summary>
internal sealed record LocalityFilter(CountryCode Country, DivisionCode? Division, string? FoldedText);
