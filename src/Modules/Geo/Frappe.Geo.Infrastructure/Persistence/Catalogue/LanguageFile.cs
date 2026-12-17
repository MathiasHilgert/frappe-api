namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A language in <c>languages.json</c>.</summary>
internal sealed record LanguageFile(string OwnName, string Direction, Dictionary<string, string> Name);
