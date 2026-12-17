using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

public static class PlatformErrors
{
    public const string DependencyUnavailableCode = "platform.dependency.unavailable";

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

    public static Error DependencyUnavailable(Type port)
    {
        ArgumentNullException.ThrowIfNull(port);
        return Error.Unavailable(DependencyUnavailableCode, $"The required dependency {port.Name} is unavailable.");
    }
}
