using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

/// <summary>What whoever edits a text needs: the original, and what there is in each language.</summary>
/// <param name="Text">What the business wrote.</param>
/// <param name="Language">The language it wrote it in.</param>
/// <param name="Translations">Every other language there is, also those with nothing yet.</param>
/// <param name="Version">The version of the profile, to send back with a change.</param>
internal sealed record ProfileTextResponse(
    string Text,
    string Language,
    IReadOnlyList<ProfileTextResponse.ProfileTranslation> Translations,
    long Version
) : IVersioned
{
    /// <summary>The text with every language it could be read in.</summary>
    /// <param name="text">The text as it is stored.</param>
    /// <param name="languages">The languages it can be translated to today.</param>
    /// <param name="version">The version of the profile.</param>
    public static ProfileTextResponse Of(TranslatedText text, IEnumerable<string> languages, long version) =>
        new(
            text.Original.Value,
            text.Language.Value,
            [
                .. languages
                    .Select(tag => Locale.Create(tag).Value)
                    .Concat(text.Translations.Keys)
                    .Concat(text.TurnedOff)
                    .Where(language => language != text.Language)
                    .Distinct()
                    .OrderBy(language => language.Value, StringComparer.Ordinal)
                    .Select(language => Of(text, language)),
            ],
            version
        );

    private static ProfileTranslation Of(TranslatedText text, Locale language)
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
    internal sealed record ProfileTranslation(
        string Language,
        string? Text,
        TranslationAuthor? By,
        bool IsOutdated,
        bool IsTurnedOff
    );
}
