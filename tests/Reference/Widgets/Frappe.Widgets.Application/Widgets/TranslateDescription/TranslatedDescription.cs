using Frappe.Widgets.Application.Widgets.GetDescription;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>The description with what there is now of each language.</summary>
/// <param name="Language">The language it is written in.</param>
/// <param name="Text">What it says there.</param>
/// <param name="Translations">What there is in other languages.</param>
/// <param name="Failed">The languages that could not be, and why. The person may ask again, or write them.</param>
internal sealed record TranslatedDescription(
    string Language,
    string Text,
    IReadOnlyList<DescriptionResponse.Translation> Translations,
    IReadOnlyList<TranslatedDescription.FailedLanguage> Failed
)
{
    /// <summary>A language with no translation.</summary>
    /// <param name="Language">Which one.</param>
    /// <param name="Reason">Why: <c>unavailable</c>, <c>not_supported</c> or <c>rejected</c>.</param>
    internal sealed record FailedLanguage(string Language, string Reason);
}
