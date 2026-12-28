using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a business tells of itself: its story, its kitchen, its people.</summary>
internal sealed record Description : IValueObject<string>
{
    public const int MaxLength = 1_000;
    public const string BlankCode = "businesses.description.blank";
    public const string TooLongCode = "businesses.description.too_long";
    public const string UnreadableCode = "businesses.description.unreadable";

    private Description(string value) => Value = value;

    public string Value { get; }

    public static Result<Description> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A description cannot be blank: leave it out.");

        var trimmed = value.Trim();
        if (WrittenText.LengthOf(trimmed) > MaxLength)
            return Error.Validation(TooLongCode, $"A description cannot be longer than {MaxLength} characters.");

        return WrittenText.IsPlain(trimmed, hasLines: true)
            ? new Description(trimmed)
            : Error.Validation(UnreadableCode, "A description cannot hold characters that nobody sees.");
    }

    public static Description FromStorage(string value) => new(value);

    /// <summary>The original of a text that is translated by itself to every language.</summary>
    public TranslatedText In(Locale language) =>
        TranslatedText.Write(language, TranslatableText.Create(Value).Value, TranslationMode.Automatic);
}
