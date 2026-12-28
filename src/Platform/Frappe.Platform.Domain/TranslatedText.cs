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
    public const string TurnedOffCode = "platform.translated_text.turned_off";

    /// <summary>Enough to tell the versions of one text apart.</summary>
    private const int FingerprintBytes = 8;

    private readonly FrozenDictionary<Locale, Translation> _translations;
    private readonly FrozenSet<Locale> _turnedOff;

    private TranslatedText(
        Locale language,
        TranslatableText original,
        TranslationMode mode,
        IEnumerable<KeyValuePair<Locale, Translation>> translations,
        IEnumerable<Locale> turnedOff
    )
    {
        Language = language;
        Original = original;
        Mode = mode;
        _translations = translations.ToFrozenDictionary();
        _turnedOff = turnedOff.Where(one => one != language).ToFrozenSet();
    }

    /// <summary>The language of the original.</summary>
    public Locale Language { get; }

    public TranslatableText Original { get; }

    public TranslationMode Mode { get; }

    /// <summary>What there is in other languages, outdated or not.</summary>
    public IReadOnlyDictionary<Locale, Translation> Translations => _translations;

    /// <summary>The languages it is not translated to, and is read in as it was written.</summary>
    public IReadOnlySet<Locale> TurnedOff => _turnedOff;

    /// <summary>Tells this original from the ones before. What is translated from it carries it back.</summary>
    public string Fingerprint => FingerprintOf(Language, Original);

    public static TranslatedText Write(Locale language, TranslatableText original, TranslationMode mode) =>
        new(language, original, mode, [], []);

    public static TranslatedText FromStorage(
        Locale language,
        TranslatableText original,
        TranslationMode mode,
        IReadOnlyDictionary<Locale, Translation> translations,
        IEnumerable<Locale>? turnedOff = null
    ) => new(language, original, mode, translations, turnedOff ?? []);

    public static string FingerprintOf(Locale language, TranslatableText original)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(original);

        // No tag has a line break, so no two pairs read the same.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{language.Value}\n{original.Value}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, FingerprintBytes));
    }

    /// <summary>
    /// The same text with these languages turned off, in place of the ones before. Nothing that was translated is lost:
    /// it is read again when its language is turned on.
    /// </summary>
    public Result<TranslatedText> TurningOff(IReadOnlyCollection<Locale> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        return languages.Contains(Language)
            ? IsAlreadyIn()
            : new TranslatedText(Language, Original, Mode, _translations, languages);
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
        return new(Language, Original, Mode, _translations.Concat(stands), _turnedOff.Union(before._turnedOff));
    }

    /// <summary>Writes a translation, or says again that the one there is still stands.</summary>
    public Result<TranslatedText> TranslateByHand(Locale to, TranslatableText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (to == Language)
            return IsAlreadyIn();

        return _turnedOff.Contains(to)
            ? Error.Validation(TurnedOffCode, $"The text is not translated to '{to}': turn it on first.")
            : With(to, new(text.Value, TranslationAuthor.Person, Fingerprint));
    }

    /// <summary>Forgets a translation. Then a machine may write that language again.</summary>
    public TranslatedText Without(Locale to) => With(_translations.Where(pair => pair.Key != to));

    /// <summary>
    /// Takes what a machine translated on its own. It is ignored when it no longer applies: a person wrote that language,
    /// the original is another since, that language was turned off, the text is not translated on its own any more, or the
    /// answer has what a person could not write.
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
            && !_turnedOff.Contains(to)
            && IsReadable(translation)
            && string.Equals(of, Fingerprint, StringComparison.Ordinal)
            && _translations.GetValueOrDefault(to) is not { By: TranslationAuthor.Person };
        return applies ? With(to, new(translation, TranslationAuthor.Machine, of)) : this;
    }

    /// <summary>
    /// The languages, of those given, it is not written in yet: what there is to ask of a machine. One a person wrote is
    /// not among them, though it is outdated: nothing would take its place. Nor is one that was turned off.
    /// </summary>
    public IReadOnlyList<Locale> MissingFrom(IEnumerable<Locale> languages) =>
        Mode == TranslationMode.Original ? [] : [.. languages.Where(IsMissing).Distinct()];

    /// <summary>Whether the original changed since somebody translated it to that language.</summary>
    public bool IsOutdated(Locale to) =>
        _translations.GetValueOrDefault(to) is { } translation && !IsOf(translation, Fingerprint);

    /// <summary>
    /// What a reader of <paramref name="reader"/> is shown: the text in their language or in the closest more general
    /// one, and otherwise the original. It is the original too when that language is turned off.
    /// </summary>
    public string For(Locale reader) => _translations.GetValueOrDefault(LanguageFor(reader))?.Text ?? Original.Value;

    /// <summary>The language <see cref="For"/> answers in, for whoever says it: a header, a screen reader.</summary>
    public Locale LanguageFor(Locale reader)
    {
        if (Mode == TranslationMode.Original)
            return Language;

        // One that is turned off ends the search: who wrote the text chose the original for whoever reads it.
        for (
            var candidate = reader;
            candidate is not null && candidate != Language && !_turnedOff.Contains(candidate);
            candidate = candidate.Parent
        )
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
        && other._turnedOff.SetEquals(_turnedOff)
        && other._translations.Count == _translations.Count
        && _translations.All(pair => other._translations.GetValueOrDefault(pair.Key) == pair.Value);

    public override int GetHashCode()
    {
        var translations = 0;
        foreach (var (language, translation) in _translations)
            translations ^= HashCode.Combine(language, translation);

        var turnedOff = 0;
        foreach (var language in _turnedOff)
            turnedOff ^= language.GetHashCode();

        return HashCode.Combine(Language, Original, Mode, translations, turnedOff);
    }

    private static bool IsOf(Translation translation, string fingerprint) =>
        string.Equals(translation.Of, fingerprint, StringComparison.Ordinal);

    private TranslatedText With(Locale to, Translation translation) =>
        With(_translations.Where(pair => pair.Key != to).Append(new(to, translation)));

    private TranslatedText With(IEnumerable<KeyValuePair<Locale, Translation>> translations) =>
        new(Language, Original, Mode, translations, _turnedOff);

    /// <summary>What a person may write, in as many lines as the original: a phrase of one line stays in one.</summary>
    private bool IsReadable(string translation) =>
        WrittenText.IsPlain(translation, hasLines: Original.Value.AsSpan().ContainsAny('\n', '\r', '\t'));

    private bool IsMissing(Locale language) =>
        language != Language && !_translations.ContainsKey(language) && !_turnedOff.Contains(language);

    private Error IsAlreadyIn() =>
        Error.Validation(SameLanguageCode, $"The text is already in '{Language}': change the original.");
}
