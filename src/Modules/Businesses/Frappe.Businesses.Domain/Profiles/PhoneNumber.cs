using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// A telephone with the code of its country, as <c>+5491155550000</c>. The spaces, dots, dashes and brackets people write
/// in one are left out. The one of a small business is often of a person.
/// </summary>
[Personal]
internal sealed record PhoneNumber : IValueObject<string>
{
    /// <summary>What may be written, with its separators. A number has 15 digits at most.</summary>
    public const int MaxLength = ContactText.MaxPhoneLength;
    public const string InvalidCode = "businesses.phone_number.invalid";

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static Result<PhoneNumber> Create(string? value) =>
        ContactText.Phone(value) is { } read
            ? new PhoneNumber(read)
            : Error.Validation(InvalidCode, "A telephone has the code of its country, such as +54 9 11 5555-0000.");

    public static PhoneNumber FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
