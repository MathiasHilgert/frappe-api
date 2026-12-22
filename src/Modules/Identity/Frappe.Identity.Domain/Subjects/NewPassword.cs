using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// A password somebody chooses. It is long and nothing else is asked of it: rules on capitals and symbols make people
/// write the same few passwords.
/// </summary>
internal sealed record NewPassword
{
    public const int MinLength = 10;
    public const int MaxLength = 128;
    public const string InvalidCode = "identity.password.invalid";
    public const string LeakedCode = "identity.password.leaked";

    public static readonly Error Leaked = Error.BusinessRule(
        LeakedCode,
        "This password is in a known leak: whoever tries passwords tries it first. Choose another."
    );

    private NewPassword(string value) => Value = value;

    public string Value { get; }

    public static Result<NewPassword> Create(string? value)
    {
        var password = PasswordText.Normalize(value);
        return password is not null && password.EnumerateRunes().Count() is >= MinLength and <= MaxLength
            ? new NewPassword(password)
            : Error.Validation(InvalidCode, "A password has 10 to 128 characters.");
    }

    // It never appears in a log or a debugger string.
    public override string ToString() => "***";
}
