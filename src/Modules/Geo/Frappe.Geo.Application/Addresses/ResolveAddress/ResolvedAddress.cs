using Frappe.Geo.Application.Localities.ListLocalities;

namespace Frappe.Geo.Application.Addresses.ResolveAddress;

/// <summary>An address with its place on the map. The module that asked keeps it: Geo keeps none.</summary>
/// <param name="Text">The whole address, in one line.</param>
/// <param name="Street">The street.</param>
/// <param name="Number">The number on the street.</param>
/// <param name="PostalCode">The postal code, when the provider knows it.</param>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
/// <param name="Locality">
/// The locality of the catalogue it is in, with the divisions above it, only when exactly one matches.
/// </param>
/// <param name="LocalityName">The name of its locality, as the provider gives it.</param>
/// <param name="RegionName">The name of its first-level division, as the provider gives it.</param>
internal sealed record ResolvedAddress(
    string Text,
    string? Street,
    string? Number,
    string? PostalCode,
    double Latitude,
    double Longitude,
    LocalitySummary? Locality,
    string? LocalityName,
    string? RegionName
);
