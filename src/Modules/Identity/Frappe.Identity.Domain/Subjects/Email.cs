using System.Net.Mail;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// Where a person is written to, and what they sign in with. Capitals make no difference: it is kept without them.
/// </summary>
[Personal]
internal sealed record Email : IValueObject<string>
{
    public const int MaxLength = 254;
    public const string InvalidCode = "identity.email.invalid";

    private Email(string value) => Value = value;

    public string Value { get; }

    public static Result<Email> Create(string? value)
    {
        var address = string.Concat((value ?? string.Empty).Trim().Select(char.ToLowerInvariant));
        return IsAddress(address)
            ? new Email(address)
            : Error.Validation(
                InvalidCode,
                "It is not an e-mail address, such as ana@example.com. It has no accents before the @."
            );
    }

    public static Email FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    // The framework also reads "Ana <ana@example.com>" and quoted names, which are not an address alone.
    private static bool IsAddress(string address) =>
        address.Length <= MaxLength
        && !address.Any(character => character is '"' or '<' or '(' or '[')
        && WrittenText.IsAddress(address)
        && DeliverableAddress.Of(address) is not null
        && MailAddress.TryCreate(address, out var read)
        && string.Equals(read.Address, address, StringComparison.Ordinal)
        && read.Host.Split('.') is { Length: > 1 } labels
        && labels.All(label => label.Length > 0);
}
