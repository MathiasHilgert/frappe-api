namespace Frappe.Geo.Application.Addresses;

/// <summary>An address as a provider gives it.</summary>
/// <param name="Text">The whole address, in one line.</param>
/// <param name="Street">The street.</param>
/// <param name="Number">The number on the street.</param>
/// <param name="PostalCode">The postal code, when the provider knows it.</param>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
/// <param name="LocalityCode">The official code of its locality, when the provider speaks in official codes.</param>
/// <param name="LocalityName">The name of its locality.</param>
/// <param name="RegionName">The name of its first-level division.</param>
internal sealed record ProviderAddress(
    string Text,
    string? Street,
    string? Number,
    string? PostalCode,
    double Latitude,
    double Longitude,
    string? LocalityCode,
    string? LocalityName,
    string? RegionName
);
