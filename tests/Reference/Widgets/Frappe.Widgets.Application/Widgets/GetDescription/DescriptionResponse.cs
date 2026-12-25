using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.Application.Widgets.GetDescription;

/// <summary>What whoever edits the description needs: the original, and what there is in each language.</summary>
internal sealed record DescriptionResponse(
    string Language,
    string Text,
    TranslationMode Mode,
    IReadOnlyList<DescriptionResponse.Translation> Translations,
    long Version
) : IVersioned
{
    public static DescriptionResponse Of(TranslatedText text, long version) =>
        new(text.Language.Value, text.Original.Value, text.Mode, TranslationsOf(text), version);

    public static IReadOnlyList<Translation> TranslationsOf(TranslatedText text) =>
        [
            .. text
                .Translations.OrderBy(pair => pair.Key.Value, StringComparer.Ordinal)
                .Select(pair => new Translation(
                    pair.Key.Value,
                    pair.Value.Text,
                    pair.Value.By,
                    text.IsOutdated(pair.Key)
                )),
        ];

    /// <summary>The text in another language.</summary>
    /// <param name="Language">The language it was translated to.</param>
    /// <param name="Text">What it says.</param>
    /// <param name="By">Who wrote it.</param>
    /// <param name="IsOutdated">Whether the original changed since.</param>
    internal sealed record Translation(string Language, string Text, TranslationAuthor By, bool IsOutdated);
}
