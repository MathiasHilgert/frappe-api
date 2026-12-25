using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Domain.Requests.Events;

/// <summary>A text and what it says in another language.</summary>
internal sealed record TextInLanguage(SourceText Original, string Translation);
