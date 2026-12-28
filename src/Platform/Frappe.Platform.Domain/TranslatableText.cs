using Frappe.Platform.Primitives;

namespace Frappe.Platform.Domain;

/// <summary>What somebody writes in one language: the original of a <see cref="TranslatedText"/>, or a translation.</summary>
public sealed record TranslatableText : IValueObject<string>
{
    public const int MaxLength = 5_000;
    public const string BlankCode = "platform.translatable_text.blank";
    public const string TooLongCode = "platform.translatable_text.too_long";

    private TranslatableText(string value) => Value = value;

    public string Value { get; }

    public static Result<TranslatableText> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation(BlankCode, "A text cannot be blank.");

        var trimmed = value.Trim();
        return WrittenText.LengthOf(trimmed) <= MaxLength
            ? new TranslatableText(trimmed)
            : Error.Validation(TooLongCode, $"A text cannot be longer than {MaxLength} characters.");
    }

    public static TranslatableText FromStorage(string value) => new(value);
}
