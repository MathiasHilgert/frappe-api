namespace Frappe.Translations.Contracts;

/// <summary>What came of one language: every text, or none.</summary>
/// <param name="Language">The language, as a BCP-47 tag.</param>
/// <param name="Texts">Every text that was asked for; none when it failed.</param>
/// <param name="Failure">
/// Why there are none: <see cref="Unavailable"/>, <see cref="NotSupported"/> or <see cref="Rejected"/>.
/// </param>
public sealed record LanguageTranslation(string Language, IReadOnlyList<TranslatedItem> Texts, string? Failure)
{
    /// <summary>Nobody translates now. Asking later may give it.</summary>
    public const string Unavailable = "unavailable";

    /// <summary>Texts of that language are not translated to this one.</summary>
    public const string NotSupported = "not_supported";

    /// <summary>The text is not taken as it is. Asking again gives the same.</summary>
    public const string Rejected = "rejected";
}
