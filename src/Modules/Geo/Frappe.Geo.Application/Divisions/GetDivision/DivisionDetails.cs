using Frappe.Geo.Application.Places;

namespace Frappe.Geo.Application.Divisions.GetDivision;

/// <summary>A division, as anyone reads it.</summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Kind">Its level, one of those its country names.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Parent">The division it hangs from, when it is not the country itself.</param>
/// <param name="Within">Every division above it, from its parent to the widest one.</param>
/// <param name="TimeZone">The IANA time zone of the division.</param>
/// <param name="IsRetired">It no longer exists. Its code still answers, for whoever stored it.</param>
internal sealed record DivisionDetails(
    string Code,
    string Country,
    PlaceKind Kind,
    string Name,
    PlaceReference? Parent,
    IReadOnlyList<PlaceReference> Within,
    string TimeZone,
    bool IsRetired
);
