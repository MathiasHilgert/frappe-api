using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>What came of one language: all its texts, by their key, or why there are none.</summary>
internal sealed record LanguageOutcome(
    Locale Language,
    IReadOnlyDictionary<string, string> Texts,
    FailureReason? Failure
);
