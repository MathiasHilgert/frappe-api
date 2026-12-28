using System.Net.Mail;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>Where the public writes to a business. The one of a small business is often of a person.</summary>
[Personal]
internal sealed record ContactEmail : IValueObject<string>
{
    public const int MaxLength = 254;
    public const string InvalidCode = "businesses.contact_email.invalid";

    private ContactEmail(string value) => Value = value;

    public string Value { get; }

    public static Result<ContactEmail> Create(string? value)
    {
        var address = value?.Trim() ?? string.Empty;
        return IsAddress(address)
            ? new ContactEmail(address)
            : Error.Validation(InvalidCode, "It is not an e-mail address, such as hola@laesquina.com.");
    }

    public static ContactEmail FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    // The framework also reads "Ana <ana@example.com>" and quoted names, which are not an address alone.
    private static bool IsAddress(string address) =>
        address.Length <= MaxLength
        && WrittenText.IsAddress(address)
        && !address.Any(character => character is '"' or '<' or '(' or '[')
        && MailAddress.TryCreate(address, out var read)
        && string.Equals(read.Address, address, StringComparison.Ordinal)
        && read.Host.Split('.') is { Length: > 1 } labels
        && labels.All(label => label.Length > 0);
}
