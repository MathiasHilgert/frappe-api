using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>What somebody types to prove who they are. Only the hash tells whether it is their password.</summary>
internal sealed record TypedPassword
{
    public const int MaxLength = PasswordText.MaxLength;

    private TypedPassword(string value) => Value = value;

    public string Value { get; }

    public static Result<TypedPassword> Create(string? value) =>
        PasswordText.Normalize(value) is { Length: > 0 } password
            ? new TypedPassword(password)
            : Error.Validation(NewPassword.InvalidCode, "Type the password.");

    // It never appears in a log or a debugger string.
    public override string ToString() => "***";
}
