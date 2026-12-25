using Frappe.Platform.Domain;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>What came of one language: all its texts, by their key, or why there are none.</summary>
/// <param name="Language">The language.</param>
/// <param name="Texts">What each text says there.</param>
/// <param name="Failure">Why there are none.</param>
/// <param name="RetryAfter">How long the provider asked to wait, when it said it.</param>
internal sealed record LanguageOutcome(
    Locale Language,
    IReadOnlyDictionary<string, string> Texts,
    FailureReason? Failure,
    TimeSpan? RetryAfter = null
);
