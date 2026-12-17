using Frappe.Geo.Application.Divisions;

namespace Frappe.Geo.Application.Localities.GetLocality;

/// <summary>A city or a town, as anyone reads it.</summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Division">The narrowest division it is in.</param>
/// <param name="Within">Every division it is in, from the narrowest to the widest one.</param>
/// <param name="Government">The division that governs it locally, when that is not one it is in.</param>
/// <param name="PartOf">The locality it is a piece of, when it is one.</param>
/// <param name="TimeZone">The IANA time zone of the place.</param>
/// <param name="IsRetired">It no longer exists. Its code still answers, for whoever stored it.</param>
internal sealed record LocalityDetails(
    string Code,
    string Country,
    string Name,
    DivisionReference Division,
    IReadOnlyList<DivisionReference> Within,
    DivisionReference? Government,
    LocalityReference? PartOf,
    string TimeZone,
    bool IsRetired
);
