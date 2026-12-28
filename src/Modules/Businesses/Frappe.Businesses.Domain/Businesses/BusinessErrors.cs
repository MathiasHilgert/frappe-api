using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

internal static class BusinessErrors
{
    public const string NotFoundCode = "businesses.business.not_found";
    public const string NotOpenCode = "businesses.business.not_open";
    public const string AlreadyClosedCode = "businesses.business.already_closed";
    public const string NotClosedCode = "businesses.business.not_closed";
    public const string TooSoonCode = "businesses.business.too_soon";
    public const string SuspendedCode = "businesses.business.is_suspended";
    public const string LimitReachedCode = "businesses.business.limit_reached";

    /// <summary>It says the same of one that does not exist and of one that is not theirs.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such business.");

    /// <summary>It was closed or suspended while somebody was changing it.</summary>
    public static readonly Error NotOpen = Error.Conflict(
        NotOpenCode,
        "The business is not open: it can only be read."
    );

    public static readonly Error AlreadyClosed = Error.Conflict(AlreadyClosedCode, "The business is closed already.");

    public static readonly Error NotClosed = Error.Conflict(NotClosedCode, "The business is not closed.");

    /// <summary>Its primary owner does not open what whoever runs the platform stopped.</summary>
    public static readonly Error Suspended = Error.Conflict(
        SuspendedCode,
        "The business is suspended: it is opened again once support lifts that."
    );

    public static Error TooSoon(TimeSpan retryAfter) =>
        Error.TooSoon(TooSoonCode, "The business was closed many times today.", retryAfter);

    public static Error LimitReached(int limit) =>
        Error.Conflict(LimitReachedCode, $"Nobody is the primary owner of more than {limit} businesses.");
}
