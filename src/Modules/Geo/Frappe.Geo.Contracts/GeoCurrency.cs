namespace Frappe.Geo.Contracts;

/// <summary>A currency accepted in a country, as other modules see it.</summary>
/// <param name="Code">Its ISO 4217 code.</param>
/// <param name="Decimals">How many decimals its amounts are written with.</param>
/// <param name="IsDefault">What the country uses unless a business chooses another.</param>
public sealed record GeoCurrency(string Code, int Decimals, bool IsDefault);
