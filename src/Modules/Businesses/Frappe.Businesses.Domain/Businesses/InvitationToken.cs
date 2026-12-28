using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>What the link of an invitation carries, as somebody says they have it.</summary>
internal sealed record InvitationToken
{
    public const int MaxLength = 512;
    public const string InvalidCode = "businesses.invitation_token.invalid";

    private InvitationToken(string value) => Value = value;

    public string Value { get; }

    public static Result<InvitationToken> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength }
            ? new InvitationToken(value)
            : Error.Validation(InvalidCode, "The token is the one of the link, as it came.");

    // It opens an account and a business: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
