namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A line of a country's divisions file. An empty column is <see langword="null"/>.</summary>
internal sealed record DivisionLine(string Code, string Kind, string Name, string? Parent, string? TimeZone);
