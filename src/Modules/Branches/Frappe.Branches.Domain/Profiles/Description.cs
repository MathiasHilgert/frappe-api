using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>What a branch tells of itself, in place of what its business tells.</summary>
internal sealed record Description : IValueObject<string>
{
    public const int MaxLength = 1_000;
    public const string BlankCode = "branches.description.blank";
    public const string TooLongCode = "branches.description.too_long";
    public const string UnreadableCode = "branches.description.unreadable";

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

    /// <summary>A translation of it is as long as it may be, and has the same rules.</summary>
    public TranslatableText AsTranslation() => TranslatableText.Create(Value).Value;

    /// <summary>The original of a text that is translated by itself to every language.</summary>
    public TranslatedText In(Locale language) =>
        TranslatedText.Write(language, TranslatableText.Create(Value).Value, TranslationMode.Automatic);
}
