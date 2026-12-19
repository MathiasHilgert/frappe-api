using Frappe.Geo.Application.Divisions;

namespace Frappe.Geo.Application.Localities.ListLocalities;

/// <summary>
/// A city or a town in a list, with the places it names by name: two of one name are told apart, and a list is shown
/// without asking for anything else.
/// </summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Division">The narrowest division it is in.</param>
/// <param name="Within">Every division it is in, from the narrowest to the widest one.</param>
/// <param name="Government">The division that governs it locally, when that is not one it is in.</param>
/// <param name="PartOf">The locality it is a piece of, when it is one.</param>
internal sealed record LocalitySummary(
    string Code,
    string Name,
    DivisionReference Division,
    IReadOnlyList<DivisionReference> Within,
    DivisionReference? Government,
    LocalityReference? PartOf
);
