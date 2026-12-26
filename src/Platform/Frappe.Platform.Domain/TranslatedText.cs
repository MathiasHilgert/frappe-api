using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Domain;

/// <summary>
/// A text a business writes in its language, with its translations. The module that owns the text keeps them here, and
/// this decides which ones stand: a machine never replaces a person, and never answers for an original that changed.
/// A text somebody reviewed in every language at once, such as those of a catalogue, is a <see cref="LocalizedText"/>.
/// </summary>
public sealed record TranslatedText
{
    public const string SameLanguageCode = "platform.translated_text.same_language";

    /// <summary>Enough to tell the versions of one text apart.</summary>
    private const int FingerprintBytes = 8;

    private readonly FrozenDictionary<Locale, Translation> _translations;

    private TranslatedText(
        Locale language,
        TranslatableText original,
        TranslationMode mode,
        IEnumerable<KeyValuePair<Locale, Translation>> translations
    )
    {
        Language = language;
        Original = original;
        Mode = mode;
        _translations = translations.ToFrozenDictionary();
    }

    /// <summary>The language of the original.</summary>
    public Locale Language { get; }

    public TranslatableText Original { get; }

    public TranslationMode Mode { get; }

    /// <summary>What there is in other languages, outdated or not.</summary>
    public IReadOnlyDictionary<Locale, Translation> Translations => _translations;

    /// <summary>Tells this original from the ones before. What is translated from it carries it back.</summary>
    public string Fingerprint => FingerprintOf(Language, Original);

    public static TranslatedText Write(Locale language, TranslatableText original, TranslationMode mode) =>
        new(language, original, mode, []);

    public static TranslatedText FromStorage(
        Locale language,
        TranslatableText original,
        TranslationMode mode,
        IReadOnlyDictionary<Locale, Translation> translations
    ) => new(language, original, mode, translations);

    public static string FingerprintOf(Locale language, TranslatableText original)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(original);

        // No tag has a line break, so no two pairs read the same.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{language.Value}\n{original.Value}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, FingerprintBytes));
    }

    /// <summary>
    /// This text, with what still stands of the translations it had before, in the languages it does not have. What a
    /// person wrote stays, and is outdated if the original is another. What a machine wrote goes with its original: it may
    /// say what is no longer true.
    /// </summary>
    public TranslatedText Keeping(TranslatedText? before)
    {
        if (before is null)
            return this;

        var fingerprint = Fingerprint;
        var stands = before._translations.Where(pair =>
            pair.Key != Language
            && !_translations.ContainsKey(pair.Key)
            && (pair.Value.By == TranslationAuthor.Person || IsOf(pair.Value, fingerprint))
        );
        return With(_translations.Concat(stands));
    }

    /// <summary>Writes a translation, or says again that the one there is still stands.</summary>
    public Result<TranslatedText> TranslateByHand(Locale to, TranslatableText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return to == Language
            ? Error.Validation(SameLanguageCode, $"The text is already in '{Language}': change the original.")
            : With(to, new(text.Value, TranslationAuthor.Person, Fingerprint));
    }

    /// <summary>Forgets a translation. Then a machine may write that language again.</summary>
    public TranslatedText Without(Locale to) => With(_translations.Where(pair => pair.Key != to));

    /// <summary>
    /// Takes what a machine translated on its own. It is ignored when it no longer applies: a person wrote that language,
    /// the original is another since, or the text is not translated on its own any more.
    /// </summary>
    /// <param name="to">The language it was translated to.</param>
    /// <param name="translation">What the machine answered.</param>
    /// <param name="of">The fingerprint of the original it translated.</param>
    public TranslatedText Accept(Locale to, string translation, string of) =>
        Mode == TranslationMode.Automatic ? AcceptAsked(to, translation, of) : this;

    /// <summary>
    /// Takes what a machine translated because a person asked for it now. The same is ignored, but a text translated by
    /// hand takes it.
    /// </summary>
    /// <param name="to">The language it was translated to.</param>
    /// <param name="translation">What the machine answered.</param>
    /// <param name="of">The fingerprint of the original it translated.</param>
    public TranslatedText AcceptAsked(Locale to, string translation, string of)
    {
        var applies =
            Mode != TranslationMode.Original
            && to != Language
            && !string.IsNullOrWhiteSpace(translation)
            && string.Equals(of, Fingerprint, StringComparison.Ordinal)
            && _translations.GetValueOrDefault(to) is not { By: TranslationAuthor.Person };
        return applies ? With(to, new(translation, TranslationAuthor.Machine, of)) : this;
    }

    /// <summary>
    /// The languages, of those given, it is not written in yet: what there is to ask of a machine. One a person wrote is
    /// not among them, though it is outdated: nothing would take its place.
    /// </summary>
    public IReadOnlyList<Locale> MissingFrom(IEnumerable<Locale> languages) =>
        Mode == TranslationMode.Original
            ? []
            : [.. languages.Where(one => one != Language && !_translations.ContainsKey(one)).Distinct()];

    /// <summary>Whether the original changed since somebody translated it to that language.</summary>
    public bool IsOutdated(Locale to) =>
        _translations.GetValueOrDefault(to) is { } translation && !IsOf(translation, Fingerprint);

    /// <summary>
    /// What a reader of <paramref name="reader"/> is shown: the text in their language or in the closest more general
    /// one, and otherwise the original.
    /// </summary>
    public string For(Locale reader) => _translations.GetValueOrDefault(LanguageFor(reader))?.Text ?? Original.Value;

    /// <summary>The language <see cref="For"/> answers in, for whoever says it: a header, a screen reader.</summary>
    public Locale LanguageFor(Locale reader)
    {
        if (Mode == TranslationMode.Original)
            return Language;

        for (var candidate = reader; candidate is not null && candidate != Language; candidate = candidate.Parent)
        {
            if (_translations.ContainsKey(candidate))
                return candidate;
        }

        return Language;
    }

    public bool Equals(TranslatedText? other) =>
        other is not null
        && other.Language == Language
        && other.Original == Original
        && other.Mode == Mode
        && other._translations.Count == _translations.Count
        && _translations.All(pair => other._translations.GetValueOrDefault(pair.Key) == pair.Value);

    public override int GetHashCode()
    {
        var translations = 0;
        foreach (var (language, translation) in _translations)
            translations ^= HashCode.Combine(language, translation);

        return HashCode.Combine(Language, Original, Mode, translations);
    }

    private static bool IsOf(Translation translation, string fingerprint) =>
        string.Equals(translation.Of, fingerprint, StringComparison.Ordinal);

    private TranslatedText With(Locale to, Translation translation) =>
        With(_translations.Where(pair => pair.Key != to).Append(new(to, translation)));

    private TranslatedText With(IEnumerable<KeyValuePair<Locale, Translation>> translations) =>
        new(Language, Original, Mode, translations);
}
