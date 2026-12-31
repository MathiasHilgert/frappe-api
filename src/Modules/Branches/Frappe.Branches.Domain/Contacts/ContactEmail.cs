using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Contacts;

/// <summary>Where the public writes to a branch. It is often of a person.</summary>
[Personal]
internal sealed record ContactEmail : IValueObject<string>
{
    public const int MaxLength = ContactText.MaxEmailLength;
    public const string InvalidCode = "branches.contact_email.invalid";

    private ContactEmail(string value) => Value = value;

    public string Value { get; }

    public static Result<ContactEmail> Create(string? value) =>
        ContactText.Email(value) is { } read
            ? new ContactEmail(read)
            : Error.Validation(InvalidCode, "It is not an e-mail address, such as palermo@laesquina.com.");

    public static ContactEmail FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
