using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// The address somebody is invited at. It is kept in one way however it is written, as the one of an account
/// is: the same address is never invited twice, and whoever comes in is compared with it.
/// </summary>
[Personal]
internal sealed record InvitedEmail : IValueObject<string>
{
    public const int MaxLength = ContactEmail.MaxLength;
    public const string InvalidCode = "businesses.invited_email.invalid";

    private InvitedEmail(string value) => Value = value;

    public string Value { get; }

    public static Result<InvitedEmail> Create(string? value)
    {
        // Letter by letter, as Identity does: the two have to end up the same.
        var typed = string.Concat((value ?? string.Empty).Trim().Select(char.ToLowerInvariant));
        return ContactEmail.Create(DeliverableAddress.Readable(typed)) is { IsSuccess: true } address
            ? new InvitedEmail(address.Value.Value)
            : Error.Validation(InvalidCode, "It is not an e-mail address, such as ana@example.com, with no accents.");
    }

    public static InvitedEmail FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
