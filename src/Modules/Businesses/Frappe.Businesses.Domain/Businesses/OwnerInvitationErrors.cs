using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class OwnerInvitationErrors
{
    public const string NotFoundCode = "businesses.owner_invitation.not_found";
    public const string AlreadyOpenCode = "businesses.owner_invitation.already_open";
    public const string OtherAddressCode = "businesses.owner_invitation.other_address";
    public const string TooSoonCode = "businesses.owner_invitation.too_soon";

    /// <summary>It says the same of one that was used, cancelled, declined or expired, and of one that never was.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "The invitation is good no more.");

    public static readonly Error AlreadyOpen = Error.Conflict(
        AlreadyOpenCode,
        "That address has an invitation already. Send its link again."
    );

    public static readonly Error OtherAddress = Error.Forbidden(
        OtherAddressCode,
        "The invitation is of another address. Sign in with the account of the one it was sent to."
    );

    public static Error TooSoon(TimeSpan retryAfter) =>
        Error.TooSoon(TooSoonCode, "That address was written to a moment ago, or many times today.", retryAfter);
}
