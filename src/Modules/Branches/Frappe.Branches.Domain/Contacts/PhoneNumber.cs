using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>
/// Where the public calls or writes to a branch, with the code of its country. It is often of a person.
/// </summary>
[Personal]
internal sealed record PhoneNumber : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxPhoneLength;
    public const string InvalidCode = "branches.phone_number.invalid";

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
