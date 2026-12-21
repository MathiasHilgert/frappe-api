using Frappe.Geo.Application.Places;

namespace Frappe.Geo.Application.Divisions.ListDivisions;

/// <summary>A division in a list, with what holds it by name: a list is shown without asking for anything else.</summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Kind">Its level, one of those its country names.</param>
/// <param name="Parent">The division it hangs from, when it is not the country itself.</param>
/// <param name="Within">Every division above it, from its parent to the widest one.</param>
internal sealed record DivisionSummary(
    string Code,
    string Name,
    PlaceKind Kind,
    PlaceReference? Parent,
    IReadOnlyList<PlaceReference> Within
);
