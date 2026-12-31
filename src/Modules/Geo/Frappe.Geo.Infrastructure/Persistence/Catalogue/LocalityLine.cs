namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A line of a country's localities file. An empty column is <see langword="null"/>.</summary>
internal sealed record LocalityLine(
    string Code,
    string Name,
    string Division,
    string? Government,
    string? TimeZone,
    string? PartOf,
    string? Centre
);
