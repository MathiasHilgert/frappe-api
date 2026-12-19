namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A currency in <c>currencies.json</c>.</summary>
internal sealed record CurrencyFile(int Decimals, Dictionary<string, string> Name);
