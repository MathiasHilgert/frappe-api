using Frappe.Geo.Domain.Languages;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Languages.ListLanguages;

/// <summary>A language with its name in every language, as it is stored.</summary>
internal sealed record LanguageName(string Tag, LocalizedText Name, string OwnName, TextDirection Direction);
