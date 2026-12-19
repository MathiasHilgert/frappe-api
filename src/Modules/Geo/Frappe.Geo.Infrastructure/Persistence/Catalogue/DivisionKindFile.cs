namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A level of a country's file.</summary>
internal sealed record DivisionKindFile(string Code, Dictionary<string, string> Name);
