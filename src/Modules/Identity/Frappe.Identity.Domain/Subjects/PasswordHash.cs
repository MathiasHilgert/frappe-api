using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>What is kept of a password: enough to check it, with how it was made, and not enough to know it.</summary>
[Secret]
internal sealed record PasswordHash(string Value) : IValueObject<string>
{
    public const int MaxLength = 256;

    public static PasswordHash FromStorage(string value) => new(value);

    // It never appears in a log or a debugger string.
    public override string ToString() => "***";
}
