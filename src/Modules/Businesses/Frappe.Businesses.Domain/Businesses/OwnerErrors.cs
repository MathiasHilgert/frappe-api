using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class OwnerErrors
{
    public const string NotFoundCode = "businesses.owner.not_found";
    public const string NotPrimaryCode = "businesses.owner.not_primary";
    public const string IsPrimaryCode = "businesses.owner.is_primary";
    public const string AlreadyOwnerCode = "businesses.owner.already_owner";
    public const string LimitReachedCode = "businesses.owner.limit_reached";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "They are not an owner of the business.");

    public static readonly Error NotPrimary = Error.Forbidden(
        NotPrimaryCode,
        "Only the primary owner decides who else owns the business."
    );

    public static readonly Error IsPrimary = Error.Conflict(
        IsPrimaryCode,
        "The primary owner hands the business over before they go."
    );

    public static readonly Error AlreadyOwner = Error.Conflict(
        AlreadyOwnerCode,
        "They are an owner of the business already."
    );

    public static readonly Error LimitReached = Error.Conflict(
        LimitReachedCode,
        $"A business has at most {Business.MostOwners} owners, with the ones who were invited."
    );
}
