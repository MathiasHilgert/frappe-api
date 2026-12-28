using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class OwnershipTransferErrors
{
    public const string NotFoundCode = "businesses.ownership_transfer.not_found";
    public const string AlreadyOpenCode = "businesses.ownership_transfer.already_open";
    public const string AlreadyPrimaryCode = "businesses.ownership_transfer.already_primary";
    public const string OtherPersonCode = "businesses.ownership_transfer.other_person";
    public const string TooSoonCode = "businesses.ownership_transfer.too_soon";

    /// <summary>It says the same of one that was withdrawn, answered or expired, and of one that never was.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "The business is not offered to anybody.");

    public static readonly Error AlreadyOpen = Error.Conflict(
        AlreadyOpenCode,
        "The business is offered already. Withdraw that offer to make another."
    );

    public static readonly Error AlreadyPrimary = Error.Conflict(
        AlreadyPrimaryCode,
        "They are the primary owner already."
    );

    public static readonly Error OtherPerson = Error.Forbidden(
        OtherPersonCode,
        "The business is offered to another owner."
    );

    public static Error TooSoon(TimeSpan retryAfter) =>
        Error.TooSoon(TooSoonCode, "They were offered a business many times today.", retryAfter);
}
