using System.Collections.Frozen;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Domain;

/// <summary>Translatable business text: one text per BCP-47 locale tag.</summary>
public sealed record LocalizedText
{
    public const string EmptyCode = "platform.localized_text.empty";
    public const string LocaleInvalidCode = "platform.localized_text.locale_invalid";
    public const string TextBlankCode = "platform.localized_text.text_blank";

    private LocalizedText(FrozenDictionary<string, string> translations) => Translations = translations;

    /// <summary>The texts by locale tag. Tags compare without regard to case.</summary>
    public IReadOnlyDictionary<string, string> Translations { get; }

    public static Result<LocalizedText> Create(IReadOnlyDictionary<string, string> translations)
    {
        ArgumentNullException.ThrowIfNull(translations);

        if (translations.Count == 0)
            return Error.Validation(EmptyCode, "A localized text needs at least one translation.");

        if (translations.Keys.Any(tag => !Locale.TryCreate(tag, out _)))
            return Error.Validation(LocaleInvalidCode, "Every locale must be a BCP-47 tag.");

        if (translations.Values.Any(string.IsNullOrWhiteSpace))
            return Error.Validation(TextBlankCode, "A translation cannot be blank.");

        return FromStorage(translations);
    }

    public static LocalizedText FromStorage(IReadOnlyDictionary<string, string> translations) =>
        new(translations.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));

    /// <summary>Returns the text for the exact locale tag, or <see langword="null"/> when there is none.</summary>
    public string? In(string locale) => Translations.GetValueOrDefault(locale);

    /// <summary>
    /// Returns the text a reader of <paramref name="locale"/> understands: the exact locale or the closest more
    /// general one, then the same for <paramref name="fallback"/>. With neither, the first translation by tag: a
    /// text in another language says more than no text.
    /// </summary>
    public string For(Locale locale, Locale? fallback = null)
    {
        ArgumentNullException.ThrowIfNull(locale);
        return Closest(locale)
            ?? (fallback is null ? null : Closest(fallback))
            ?? Translations.MinBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).Value;
    }

    public bool Equals(LocalizedText? other) =>
        other is not null
        && other.Translations.Count == Translations.Count
        && Translations.All(pair =>
            other.Translations.TryGetValue(pair.Key, out var text)
            && string.Equals(text, pair.Value, StringComparison.Ordinal)
        );

    public override int GetHashCode()
    {
        var hash = 0;
        foreach (var pair in Translations)
        {
            hash ^= HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(pair.Key),
                StringComparer.Ordinal.GetHashCode(pair.Value)
            );
        }

        return hash;
    }

    private string? Closest(Locale locale)
    {
        for (var candidate = locale; candidate is not null; candidate = candidate.Parent)
        {
            if (In(candidate.Value) is { } text)
                return text;
        }

        return null;
    }
}
