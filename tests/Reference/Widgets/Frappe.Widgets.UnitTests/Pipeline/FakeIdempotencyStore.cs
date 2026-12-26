using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

internal sealed class FakeIdempotencyStore(UnitOfWorkLog log) : IIdempotencyStore
{
    private readonly HashSet<string> _held = new(StringComparer.Ordinal);

    /// <summary>What the store says about a key whose commit outcome is unknown.</summary>
    public IdempotentResponse? Landed { get; set; }

    public ValueTask<IdempotencyReservation> ReserveAsync(
        IdempotencyRequest request,
        CancellationToken cancellationToken
    )
    {
        log.Entries.Add("reserve");
        log.OpenWhenAnotherConnectionWasAsked.Add(log.Open);
        return ValueTask.FromResult(
            new IdempotencyReservation(_held.Add(request.Key) ? IdempotencyState.Held : IdempotencyState.InProgress)
        );
    }

    public ValueTask<IdempotentResponse?> FindCompletedAsync(
        IdempotencyRequest request,
        CancellationToken cancellationToken
    )
    {
        log.OpenWhenAnotherConnectionWasAsked.Add(log.Open);
        return ValueTask.FromResult(Landed);
    }

    public ValueTask<bool> CompleteAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(true);

    public ValueTask CompleteSeparatelyAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    ) => ValueTask.CompletedTask;

    public ValueTask ReleaseAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        _held.Remove(request.Key);
        return ValueTask.CompletedTask;
    }
}
