using Frappe.Geo.Application.Localities.GetLocality;

namespace Frappe.Geo.Application.Localities.GetSite;

/// <summary>What follows from being in a locality.</summary>
/// <param name="Code">The code of the locality.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Country">The country it is in.</param>
/// <param name="Currency">The one its country uses by default.</param>
/// <param name="TimeZone">Its IANA time zone.</param>
/// <param name="Centre">About the middle of it; none where its source gives none.</param>
/// <param name="IsRetired">The locality no longer exists, or the platform no longer works in its country.</param>
internal sealed record Site(
    string Code,
    string Name,
    string Country,
    string Currency,
    string TimeZone,
    LocalityCentre? Centre,
    bool IsRetired
);
