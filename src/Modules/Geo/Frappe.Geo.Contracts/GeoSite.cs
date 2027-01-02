namespace Frappe.Geo.Contracts;

/// <summary>What follows from being in a city or a town, for a module that puts something there.</summary>
/// <param name="Code">The code of the locality, which is what a module stores.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Currency">The ISO 4217 code of the currency its country uses by default.</param>
/// <param name="TimeZone">The IANA time zone of the place.</param>
/// <param name="Centre">About the middle of it; none where its source gives none.</param>
/// <param name="IsRetired">It no longer exists, or the platform no longer works in its country.</param>
public sealed record GeoSite(
    string Code,
    string Name,
    string Country,
    string Currency,
    string TimeZone,
    GeoPoint? Centre,
    bool IsRetired
);
