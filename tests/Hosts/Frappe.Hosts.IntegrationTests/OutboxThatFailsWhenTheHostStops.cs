using Frappe.Platform.Messaging;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>An outbox with nothing in it, whose measure is under way when the host stops and then fails.</summary>
internal sealed class OutboxThatFailsWhenTheHostStops : IOutboxStore
{
    private readonly TaskCompletionSource _measuring = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends once somebody is measuring.</summary>
    public Task Measuring => _measuring.Task;

    public async ValueTask<OutboxBacklog> BacklogAsync(string moduleName, CancellationToken cancellationToken)
    {
        _measuring.TrySetResult();
        TaskCompletionSource stopping = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = cancellationToken.Register(() => stopping.TrySetResult());
        await stopping.Task;
        throw new InvalidOperationException("The database went away.");
    }

    public ValueTask<OutboxClaim> ClaimAsync(
        string moduleName,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(new OutboxClaim(Guid.CreateVersion7(), []));

    public ValueTask SettleAsync(
        string moduleName,
        OutboxClaim claim,
        IReadOnlyCollection<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    ) => ValueTask.CompletedTask;

    public ValueTask AppendAsync(
        string moduleName,
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken
    ) => ValueTask.CompletedTask;
}
