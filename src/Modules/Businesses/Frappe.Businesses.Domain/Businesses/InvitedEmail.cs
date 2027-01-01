using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// The address somebody is invited at. It is kept without capitals, as the one of an account is: the same mailbox is
/// never invited twice, and whoever comes in is compared with it.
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
        var address = ContactEmail.Create(string.Concat((value ?? string.Empty).Select(char.ToLowerInvariant)));
        return address.IsSuccess && DeliverableAddress.Of(address.Value.Value) is not null
            ? new InvitedEmail(address.Value.Value)
            : Error.Validation(
                InvalidCode,
                "It is not an e-mail address, such as ana@example.com. It has no accents before the @."
            );
    }

    public static InvitedEmail FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
