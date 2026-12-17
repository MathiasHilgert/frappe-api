using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Currencies.ListCurrencies;

/// <summary>A currency with its name in every language, as it is stored.</summary>
internal sealed record CurrencyName(string Code, LocalizedText Name, int Decimals);
