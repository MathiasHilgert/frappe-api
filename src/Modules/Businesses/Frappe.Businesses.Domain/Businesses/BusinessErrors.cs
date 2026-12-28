using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class BusinessErrors
{
    public const string NotFoundCode = "businesses.business.not_found";
    public const string LimitReachedCode = "businesses.business.limit_reached";

    /// <summary>It says the same of one that does not exist and of one that is not theirs.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such business.");

    public static Error LimitReached(int limit) =>
        Error.Conflict(LimitReachedCode, $"Nobody is the primary owner of more than {limit} businesses.");
}
