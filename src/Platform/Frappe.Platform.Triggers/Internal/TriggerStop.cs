using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>Why a run ends without the value of its handler. A step that lets the run go on gives none.</summary>
internal sealed record TriggerStop(TriggerStatus Status, Error? Error = null)
{
    /// <summary>What the store said of the idempotency key, when that is what ended the run.</summary>
    public IdempotencyReservation? Idempotency { get; init; }

    public TriggerOutcome<T> Outcome<T>(TriggerAttempt attempt) =>
        new(Status, default, Error, attempt.Steps) { Idempotency = Idempotency };
}
