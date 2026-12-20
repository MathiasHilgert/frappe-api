namespace Frappe.Geo.Domain.Holidays;

/// <summary>The file the government publishes for one year, read.</summary>
/// <param name="Year">The year it covers.</param>
/// <param name="Source">Where it was read.</param>
/// <param name="Version">A fingerprint of its content, which a reviewed file names to accept it.</param>
/// <param name="Language">The language its names are written in.</param>
/// <param name="Entries">Its holidays of that year.</param>
internal sealed record OfficialEdition(
    int Year,
    string Source,
    string Version,
    string Language,
    IReadOnlyList<OfficialEntry> Entries
);
