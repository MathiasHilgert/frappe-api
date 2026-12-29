namespace Frappe.Geo.Contracts;

/// <summary>A city or a town, as other modules see it.</summary>
/// <param name="Code">The country, a hyphen and its official code, which is what a module stores.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Division">The narrowest division it is in.</param>
/// <param name="Within">Every division it is in, from the narrowest to the widest one.</param>
/// <param name="Government">The division that governs it locally, when that is not one it is in.</param>
/// <param name="PartOf">The locality it is a piece of, when it is one.</param>
/// <param name="TimeZone">The IANA time zone of the place.</param>
/// <param name="Centre">About the middle of it; none where its source gives none.</param>
/// <param name="IsRetired">It no longer exists.</param>
public sealed record GeoLocality(
    string Code,
    string Country,
    string Name,
    GeoDivisionReference Division,
    IReadOnlyList<GeoDivisionReference> Within,
    GeoDivisionReference? Government,
    GeoLocalityReference? PartOf,
    string TimeZone,
    GeoPoint? Centre,
    bool IsRetired
);
