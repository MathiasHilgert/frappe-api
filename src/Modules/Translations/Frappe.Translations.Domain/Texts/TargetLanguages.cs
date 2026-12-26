using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Texts;

/// <summary>To which languages a text is translated.</summary>
internal static class TargetLanguages
{
    /// <summary>
    /// Those a provider gives for a text. Never its own in another variant: a provider gives the same text back and
    /// charges for it, and its reader already understands the original.
    /// </summary>
    public static IReadOnlyList<Locale> Of(Locale source, IEnumerable<Locale> given) =>
        [.. given.Where(one => !string.Equals(one.Language, source.Language, StringComparison.Ordinal))];
}
