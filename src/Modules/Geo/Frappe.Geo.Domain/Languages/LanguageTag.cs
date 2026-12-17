using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Languages;

/// <summary>The BCP-47 tag of a language: <c>es</c>, or <c>pt-BR</c> for a variant. It is tied to no country.</summary>
internal readonly record struct LanguageTag(string Value) : IValueObject<string>;
