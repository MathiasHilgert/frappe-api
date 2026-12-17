using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Messaging.Nats;

/// <summary>The knobs of the relay and the consumers. The defaults are the platform's contract.</summary>
public sealed class MessagingOptions
{
    public const string Section = "Messaging";

    /// <summary>The delay before each redelivery of a transient failure. Its length plus one is the delivery limit.</summary>
    public IReadOnlyList<TimeSpan> RetrySchedule { get; set; } =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(10),
    ];

    /// <summary>How long the server waits for an acknowledgement before redelivering. Long handlers extend it.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan AckWait { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How many messages one consumer processes at once.</summary>
    [Range(1, 1024)]
    public int Concurrency { get; set; } = 16;

    /// <summary>How often the relay looks at an outbox when nothing wakes it earlier.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>How often the age of what waits is measured.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "00:05:00")]
    public TimeSpan BacklogInterval { get; set; } = TimeSpan.FromSeconds(15);

    [Range(1, 10_000)]
    public int BatchSize { get; set; } = 100;

    /// <summary>How long in-flight messages get to finish when the host stops.</summary>
    public TimeSpan ShutdownGrace { get; set; } = TimeSpan.FromSeconds(25);

    /// <summary>The stream's deduplication window. It only narrows duplicates; the inbox is the guarantee.</summary>
    public TimeSpan DuplicateWindow { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>The first delivery plus one per retry.</summary>
    public int MaxDeliver => RetrySchedule.Count + 1;
}
