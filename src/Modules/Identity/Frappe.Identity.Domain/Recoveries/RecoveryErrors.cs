using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Recoveries;

internal static class RecoveryErrors
{
    public const string NothingToGiveBackCode = "identity.recovery.nothing_to_give_back";
    public const string AddressInUseCode = "identity.recovery.address_in_use";

    public static readonly Error NothingToGiveBack = Error.NotFound(
        NothingToGiveBackCode,
        "No account had that address and changed it in the last 30 days."
    );

    public static readonly Error AddressInUse = Error.Conflict(
        AddressInUseCode,
        "Another account has that address now, so it cannot be given back to this one."
    );
}
