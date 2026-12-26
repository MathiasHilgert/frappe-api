using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Messaging.Nats;

/// <summary>The knobs of the relay and the consumers. The defaults are the platform's contract.</summary>
public sealed class MessagingOptions : IValidatableObject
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

    /// <summary>
    /// How long a relay has a batch for itself. It publishes for half of it at most, and has the other half to say so:
    /// what the stream did not acknowledge by then is sent again. It is also how long the messages of a relay that was
    /// killed wait for another one.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan Lease { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long in-flight messages get to finish when the host stops.</summary>
    public TimeSpan ShutdownGrace { get; set; } = TimeSpan.FromSeconds(25);

    /// <summary>The stream's deduplication window. It only narrows duplicates; the inbox is the guarantee.</summary>
    public TimeSpan DuplicateWindow { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long a module's stream keeps a message, handled or not: as long as its outbox does. A scheduled one is kept
    /// until it is due.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "30.00:00:00")]
    public TimeSpan StreamRetention { get; set; } = TimeSpan.FromDays(7);

    /// <summary>How long a dead letter waits to be replayed.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "30.00:00:00")]
    public TimeSpan DeadLetterRetention { get; set; } = TimeSpan.FromDays(28);

    /// <summary>The first delivery plus one per retry.</summary>
    public int MaxDeliver => RetrySchedule.Count + 1;

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StreamRetention + DeadLetterRetention >= InboxMemory.Length)
            yield return new(
                $"A message and its dead letter are kept for less than the {InboxMemory.Length.TotalDays} days an inbox remembers.",
                [nameof(StreamRetention), nameof(DeadLetterRetention)]
            );

        // The server refuses the first. The second would drop a lost message that is sent again after half an hour.
        if (
            DuplicateWindow > StreamRetention
            || DuplicateWindow > DeadLetterRetention
            || DuplicateWindow >= TimeSpan.FromMinutes(30)
        )
            yield return new(
                "The deduplication window is shorter than 30 minutes, and no longer than a message is kept.",
                [nameof(DuplicateWindow), nameof(StreamRetention), nameof(DeadLetterRetention)]
            );

        // What a killed relay had sent is then sent again while the stream still remembers it.
        if (Lease >= DuplicateWindow)
            yield return new(
                "A relay has a batch for less than the deduplication window.",
                [nameof(Lease), nameof(DuplicateWindow)]
            );
    }
}
