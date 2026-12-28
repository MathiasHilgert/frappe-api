using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class BusinessErrors
{
    public const string NotFoundCode = "businesses.business.not_found";
    public const string NotOpenCode = "businesses.business.not_open";
    public const string LimitReachedCode = "businesses.business.limit_reached";

    /// <summary>It says the same of one that does not exist and of one that is not theirs.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such business.");

    /// <summary>It was closed or suspended while somebody was changing it.</summary>
    public static readonly Error NotOpen = Error.Conflict(
        NotOpenCode,
        "The business is not open: it can only be read."
    );

    public static Error LimitReached(int limit) =>
        Error.Conflict(LimitReachedCode, $"Nobody is the primary owner of more than {limit} businesses.");
}
