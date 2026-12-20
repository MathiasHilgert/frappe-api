namespace Frappe.Geo.Domain.Holidays;

/// <summary>A version of the official file that a person read and accepted, however much it changes.</summary>
/// <param name="Year">The year of the file.</param>
/// <param name="Version">Its fingerprint, as the alert gave it.</param>
internal sealed record AcceptedVersion(int Year, string Version);
