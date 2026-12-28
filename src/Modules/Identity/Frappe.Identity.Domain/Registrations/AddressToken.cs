using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Registrations;

/// <summary>What a link that another module sent to an address carries. Only that module can say whether it is good.</summary>
internal sealed record AddressToken
{
    public const int MaxLength = 512;
    public const string InvalidCode = "identity.address_token.invalid";

    private AddressToken(string value) => Value = value;

    public string Value { get; }

    public static Result<AddressToken> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength }
            ? new AddressToken(value)
            : Error.Validation(InvalidCode, "The token is the one of the link, as it came.");

    // It opens an account: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
