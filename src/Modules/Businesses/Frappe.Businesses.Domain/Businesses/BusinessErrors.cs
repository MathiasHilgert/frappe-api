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
    public const string AlreadySuspendedCode = "businesses.business.already_suspended";
    public const string NotSuspendedCode = "businesses.business.not_suspended";
    public const string ArchivedCode = "businesses.business.is_archived";
    public const string NotArchivedCode = "businesses.business.not_archived";
    public const string ErasedCode = "businesses.business.is_erased";
    public const string NothingToUndoCode = "businesses.business.nothing_to_undo";
    public const string NoSuchPersonCode = "businesses.person.not_found";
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

    public static readonly Error AlreadySuspended = Error.Conflict(
        AlreadySuspendedCode,
        "The business is suspended already."
    );

    public static readonly Error NotSuspended = Error.Conflict(NotSuspendedCode, "The business is not suspended.");

    public static readonly Error Archived = Error.Conflict(
        ArchivedCode,
        "The business is archived, and nobody enters it: there is nothing to suspend."
    );

    public static readonly Error NotArchived = Error.Conflict(
        NotArchivedCode,
        "The business is not archived. Its primary owner opens one that is closing."
    );

    public static readonly Error Erased = Error.Conflict(
        ErasedCode,
        "The business was erased, and does not come back."
    );

    /// <summary>What was done with the account when its owner had it is theirs, and stays.</summary>
    public static readonly Error NothingToUndo = Error.Conflict(
        NothingToUndoCode,
        "Nothing was done here while somebody else had that account. If it was not given back yet, give it back first."
    );

    public static readonly Error NoSuchPerson = Error.NotFound(NoSuchPersonCode, "Nobody has an account with that id.");

    public static Error TooSoon(TimeSpan retryAfter) =>
        Error.TooSoon(TooSoonCode, "The business was closed many times today.", retryAfter);

    /// <summary>It stops creating and nothing else: whoever accepts a business that is handed over may pass it.</summary>
    public static Error LimitReached(int limit) =>
        Error.Conflict(LimitReachedCode, $"A person who already has {limit} businesses creates no more.");
}
