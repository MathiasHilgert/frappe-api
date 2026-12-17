using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Application.Divisions.ListDivisions;

/// <summary>What a list of divisions is narrowed by. The text is already folded, as the stored names are.</summary>
internal sealed record DivisionFilter(CountryCode Country, string? Kind, DivisionCode? Parent, string? FoldedText);
