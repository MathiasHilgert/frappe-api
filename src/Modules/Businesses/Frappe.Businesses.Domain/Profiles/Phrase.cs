using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>The line a business says of itself, under its name.</summary>
internal sealed record Phrase : IValueObject<string>
{
    public const int MaxLength = 80;
    public const string BlankCode = "businesses.phrase.blank";
    public const string TooLongCode = "businesses.phrase.too_long";
    public const string UnreadableCode = "businesses.phrase.unreadable";

    private Phrase(string value) => Value = value;

    public string Value { get; }

    public static Result<Phrase> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A phrase cannot be blank: leave it out.");

        var trimmed = value.Trim();
        if (WrittenText.LengthOf(trimmed) > MaxLength)
            return Error.Validation(TooLongCode, $"A phrase cannot be longer than {MaxLength} characters.");

        return WrittenText.IsPlain(trimmed)
            ? new Phrase(trimmed)
            : Error.Validation(UnreadableCode, "A phrase cannot hold characters that nobody sees.");
    }

    public static Phrase FromStorage(string value) => new(value);

    /// <summary>The original of a text that is translated by itself to every language.</summary>
    public TranslatedText In(Locale language) =>
        TranslatedText.Write(language, TranslatableText.Create(Value).Value, TranslationMode.Automatic);
}
