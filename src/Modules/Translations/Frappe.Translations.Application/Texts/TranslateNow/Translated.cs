namespace Frappe.Translations.Application.Texts.TranslateNow;

/// <summary>What came of each language.</summary>
internal sealed record Translated(IReadOnlyList<LanguageOutcome> Languages);
