using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Codes;

/// <summary>The six digits a person reads in a mail and types.</summary>
internal sealed record OneTimeCode
{
    public const int MinLength = 6;
    public const int MaxLength = 6;
    public const string InvalidCode = "identity.code.invalid";

    private OneTimeCode(string value) => Value = value;

    public string Value { get; }

    public static Result<OneTimeCode> Create(string? value) =>
        value is { Length: MaxLength } && value.All(char.IsAsciiDigit)
            ? new OneTimeCode(value)
            : Error.Validation(InvalidCode, "A code has six digits.");

    // It opens an account: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
