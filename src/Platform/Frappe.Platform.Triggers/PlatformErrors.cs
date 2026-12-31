using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

public static class PlatformErrors
{
    public const string DependencyUnavailableCode = "platform.dependency.unavailable";

    public const string WaitedTooLongCode = "platform.persistence.waited_too_long";

    public const string VersionMismatchCode = "platform.request.version_mismatch";

    public const string KeyRetentionExceededCode = "platform.messaging.key_retention_exceeded";

    /// <summary>The message is older than the provider's memory of its idempotency key, so a repeat would go unnoticed.</summary>
    public static readonly Error KeyRetentionExceeded = Error.Conflict(
        KeyRetentionExceededCode,
        "The message is older than the retention of the provider's idempotency keys."
    );

    /// <summary>The aggregate is no longer at the version the caller expected to change.</summary>
    public static readonly Error VersionMismatch = Error.Conflict(
        VersionMismatchCode,
        "The resource is not at the version named in If-Match."
    );

    /// <summary>
    /// Something the trigger needs does not answer. It reaches whoever sent the request, so it does not say what: that
    /// is in the logs.
    /// </summary>
    public static readonly Error DependencyUnavailable = Error.Unavailable(
        DependencyUnavailableCode,
        "Something this request needs is out of reach: wait the seconds Retry-After says, then send it again."
    );

    /// <summary>
    /// What the trigger needed was busy for longer than it may wait, most likely because somebody else was changing it.
    /// </summary>
    public static readonly Error WaitedTooLong = Error.Unavailable(
        WaitedTooLongCode,
        "What this request needs was busy for too long: wait the seconds Retry-After says, then send it again."
    );
}
