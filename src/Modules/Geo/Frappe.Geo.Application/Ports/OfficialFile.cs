namespace Frappe.Geo.Application.Ports;

/// <summary>The file of one year as it came, before its types become categories.</summary>
/// <param name="Coverage">The year the file says it covers.</param>
/// <param name="Source">Where it was read.</param>
/// <param name="Version">A fingerprint of its bytes.</param>
/// <param name="Language">The language its names are written in.</param>
/// <param name="Lines">Its lines, each with the type the file gives it.</param>
internal sealed record OfficialFile(
    string? Coverage,
    string Source,
    string Version,
    string Language,
    IReadOnlyList<OfficialLine> Lines
);
