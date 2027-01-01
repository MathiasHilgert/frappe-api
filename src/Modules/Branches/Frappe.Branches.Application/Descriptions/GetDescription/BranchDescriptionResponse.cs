using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Descriptions.GetDescription;

/// <summary>
/// What whoever edits the description of a branch needs: the original, and what there is in each language.
/// </summary>
/// <param name="Text">What the branch tells.</param>
/// <param name="Language">The language it is written in.</param>
/// <param name="Translations">Every other language there is, also those with nothing yet.</param>
/// <param name="Version">The version of the profile of the branch, to send back with a change.</param>
internal sealed record BranchDescriptionResponse(
    string Text,
    string Language,
    IReadOnlyList<BranchDescriptionResponse.BranchDescriptionTranslation> Translations,
    long Version
) : IVersioned
{
    /// <summary>The text with every language it could be read in.</summary>
    /// <param name="text">The text as it is stored.</param>
    /// <param name="languages">The languages a translation may be written in, also those that nobody translates to by
    /// itself.</param>
    /// <param name="version">The version of its profile.</param>
    public static BranchDescriptionResponse Of(TranslatedText text, IEnumerable<Locale> languages, long version) =>
        new(
            text.Original.Value,
            text.Language.Value,
            [
                .. languages
                    .Concat(text.Translations.Keys)
                    .Concat(text.TurnedOff)
                    .Where(language => language != text.Language)
                    .Distinct()
                    .OrderBy(language => language.Value, StringComparer.Ordinal)
                    .Select(language => Of(text, language)),
            ],
            version
        );

    private static BranchDescriptionTranslation Of(TranslatedText text, Locale language)
    {
        var made = text.Translations.GetValueOrDefault(language);
        return new(language.Value, made?.Text, made?.By, text.IsOutdated(language), text.TurnedOff.Contains(language));
    }

    /// <summary>The text in another language.</summary>
    /// <param name="Language">Which one.</param>
    /// <param name="Text">What it says; none while nobody has translated it.</param>
    /// <param name="By">Who wrote it.</param>
    /// <param name="IsOutdated">Whether the original changed since.</param>
    /// <param name="IsTurnedOff">Whether whoever reads that language is shown the original instead.</param>
    internal sealed record BranchDescriptionTranslation(
        string Language,
        string? Text,
        TranslationAuthor? By,
        bool IsOutdated,
        bool IsTurnedOff
    );
}
