using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Currencies;

/// <summary>The ISO 4217 code of a currency in three capital letters: <c>ARS</c>.</summary>
internal readonly record struct CurrencyCode(string Value) : IValueObject<string>;
