namespace Frappe.Platform.Triggers;

/// <summary>
/// Keeps the idempotency keys of endpoint runs and the responses they produced. Provided by the persistence
/// capability. Everything but <see cref="CompleteAsync"/> uses its own short-lived connection and commits
/// independently, so a reservation survives the trigger's rollback.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>Reserves the key for this run, or says why it cannot be reserved.</summary>
    ValueTask<IdempotencyReservation> ReserveAsync(IdempotencyRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The response stored for the key, if its unit of work committed. A retry after a commit whose outcome is
    /// unknown asks this before it runs the body again.
    /// </summary>
    ValueTask<IdempotentResponse?> FindCompletedAsync(IdempotencyRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the response inside the trigger's unit of work, so the response and the effects commit together.
    /// Returns <see langword="false"/> when this run no longer holds the key: its lease expired and another run
    /// took it.
    /// </summary>
    ValueTask<bool> CompleteAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    );

    /// <summary>Stores the response of a run that was rolled back, so a retry is answered the same way.</summary>
    ValueTask CompleteSeparatelyAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    );

    /// <summary>Gives the key back after a failure that says nothing about the request, so a retry runs.</summary>
    ValueTask ReleaseAsync(IdempotencyRequest request, CancellationToken cancellationToken);
}
