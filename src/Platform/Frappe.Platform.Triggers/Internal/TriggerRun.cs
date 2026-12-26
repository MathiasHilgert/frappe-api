namespace Frappe.Platform.Triggers.Internal;

/// <summary>One run of a trigger: what its attempts share, however many times it is retried.</summary>
internal sealed class TriggerRun(TriggerInvocation invocation, Guid operationId)
{
    public TriggerInvocation Invocation { get; } = invocation;

    public TriggerDescriptor Descriptor => Invocation.Descriptor;

    public Guid OperationId { get; } = operationId;

    /// <summary>What the run did once and no attempt repeats.</summary>
    public Dictionary<string, object?> Done { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Whether an attempt already reserved the idempotency key: a retried one must not find the reservation of its
    /// own run and answer as a duplicate.
    /// </summary>
    public bool IsKeyHeld { get; set; }
}
