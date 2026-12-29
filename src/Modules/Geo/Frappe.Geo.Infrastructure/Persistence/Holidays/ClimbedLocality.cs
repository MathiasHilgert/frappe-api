namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

/// <summary>A locality, with the widest division above it and the one that governs it.</summary>
internal sealed record ClimbedLocality(string Locality, string Country, string Widest, string? Government);
