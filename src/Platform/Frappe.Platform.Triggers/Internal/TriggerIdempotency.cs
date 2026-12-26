using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>The idempotency key of a run: only one request does the work of a key.</summary>
internal static class TriggerIdempotency
{
    /// <summary>Reserves the key, or says how this request ends because another one has it.</summary>
    public static async ValueTask<TriggerStop?> ReserveAsync(
        TriggerAttempt attempt,
        IdempotencyRequest key,
        CancellationToken cancellationToken
    )
    {
        attempt.Steps.Add(TriggerStep.IdempotencyReservation);
        var store = attempt.Services.GetRequiredService<IIdempotencyStore>();
        if (attempt.Run.IsKeyHeld)
        {
            // A retry after a commit whose outcome was unknown: when the commit landed, nothing runs again.
            return await store.FindCompletedAsync(key, cancellationToken) is { } landed
                ? Duplicate(new(IdempotencyState.Completed, landed))
                : null;
        }

        var reservation = await store.ReserveAsync(key, cancellationToken);
        if (reservation.State != IdempotencyState.Held)
            return Duplicate(reservation);

        attempt.Run.IsKeyHeld = true;
        return null;
    }

    private static TriggerStop Duplicate(IdempotencyReservation reservation) =>
        new(TriggerStatus.Duplicate) { Idempotency = reservation };
}
