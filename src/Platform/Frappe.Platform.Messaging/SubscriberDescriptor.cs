using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging;

/// <summary>A subscriber found in a module's Presentation, with everything its attributes declare.</summary>
public sealed record SubscriberDescriptor
{
    public required Type Subscriber { get; init; }

    public required MessageDescriptor Message { get; init; }

    /// <summary>The consuming module, whose schema holds the inbox row.</summary>
    public required string Module { get; init; }

    /// <summary>The name of the durable consumer, which is also the inbox consumer.</summary>
    public required string Consumer { get; init; }

    /// <summary>How the trigger pipeline sees this subscriber.</summary>
    public required TriggerDescriptor Trigger { get; init; }

    /// <summary>Error codes that are retried instead of terminated.</summary>
    public required IReadOnlySet<string> RetryCodes { get; init; }

    /// <summary>
    /// Platform error codes that dead-letter the message at once. Without this an error of the platform is always
    /// retried.
    /// </summary>
    public IReadOnlySet<string> FinalCodes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public required bool LatestStateOnly { get; init; }

    /// <summary>How many a host handles at once, when the subscriber says less than the rest.</summary>
    public int? AtOnce { get; init; }
}
