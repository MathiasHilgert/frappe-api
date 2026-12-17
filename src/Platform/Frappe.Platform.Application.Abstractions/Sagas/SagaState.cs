namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>
/// The state of one saga, a row in its module's schema. The platform owns the members declared here; a saga adds
/// its own, among them the key its messages correlate on.
/// </summary>
public abstract class SagaState
{
    public Guid Id { get; internal set; }

    /// <summary>Incremented by every step, so two steps of one saga never commit over each other.</summary>
    public long Version { get; internal set; }

    public DateTimeOffset StartedAt { get; internal set; }

    /// <summary>When the last timeout requested so far fires. A saga still open after it waits for nothing.</summary>
    public DateTimeOffset? Deadline { get; internal set; }

    /// <summary>A completed saga keeps its row, so a replayed start never runs the process again.</summary>
    public DateTimeOffset? CompletedAt { get; internal set; }

    public bool IsCompleted => CompletedAt is not null;
}
