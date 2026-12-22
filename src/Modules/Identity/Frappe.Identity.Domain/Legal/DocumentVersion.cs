using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Legal;

/// <summary>The name of a version, as whoever publishes it writes it: <c>2026-12</c>.</summary>
internal sealed record DocumentVersion : IValueObject<string>
{
    public const int MaxLength = 32;
    public const string InvalidCode = "identity.document_version.invalid";

    private const string Rule =
        "A version starts with a letter or a digit, and goes on with letters, digits, dots and hyphens, up to 32.";

    private DocumentVersion(string value) => Value = value;

    public string Value { get; }

    public static Result<DocumentVersion> Create(string? value)
    {
        var isValid =
            value is { Length: > 0 and <= MaxLength }
            && char.IsAsciiLetterOrDigit(value[0])
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-');
        return isValid ? new DocumentVersion(value!) : Error.Validation(InvalidCode, Rule);
    }

    public static DocumentVersion FromStorage(string value) => new(value);
}
