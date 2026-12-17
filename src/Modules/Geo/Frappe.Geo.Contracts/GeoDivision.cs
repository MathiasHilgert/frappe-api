namespace Frappe.Geo.Contracts;

/// <summary>A division of a country, as other modules see it. A city or a town is a <see cref="GeoLocality"/>.</summary>
/// <param name="Code">The country, a hyphen and its official code, which is what a module stores.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Kind">Its level, one of those its country names.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Parent">The division it hangs from, when it is not the country itself.</param>
/// <param name="Within">Every division above it, from its parent to the widest one.</param>
/// <param name="TimeZone">The IANA time zone of the division.</param>
/// <param name="IsRetired">It no longer exists.</param>
public sealed record GeoDivision(
    string Code,
    string Country,
    string Kind,
    string Name,
    GeoDivisionReference? Parent,
    IReadOnlyList<GeoDivisionReference> Within,
    string TimeZone,
    bool IsRetired
);
