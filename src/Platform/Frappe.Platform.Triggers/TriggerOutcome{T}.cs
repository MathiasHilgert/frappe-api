using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

/// <summary>The outcome of one trigger run.</summary>
/// <typeparam name="T">The type the trigger body returns.</typeparam>
/// <param name="Status">What happened.</param>
/// <param name="Value">What the body returned, when it ran.</param>
/// <param name="Error">The platform's own error: an unavailable dependency or a failed commit.</param>
/// <param name="Steps">The steps that ran, in order.</param>
public sealed record TriggerOutcome<T>(TriggerStatus Status, T? Value, Error? Error, IReadOnlyList<TriggerStep> Steps)
{
    /// <summary>Why an idempotency key could not be reserved, when that is what made the run a duplicate.</summary>
    public IdempotencyReservation? Idempotency { get; init; }
}
