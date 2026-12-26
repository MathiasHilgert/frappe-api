using Frappe.Platform.Messaging;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// The outbox for a host that may stop at any moment: a database that answers nothing does not hold it up. What a claim
/// that was cancelled took, if it took anything, is free again when its lease ends.
/// </summary>
internal sealed class PromptOutboxStore(IOutboxStore inner, TimeProvider time) : IOutboxStore
{
    public async ValueTask<OutboxClaim> ClaimAsync(
        string moduleName,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken
    ) =>
        await PromptCancellation.RunAsync(
            token => inner.ClaimAsync(moduleName, batchSize, lease, token),
            time,
            cancellationToken
        );

    public async ValueTask SettleAsync(
        string moduleName,
        OutboxClaim claim,
        IReadOnlyCollection<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    ) =>
        await PromptCancellation.RunAsync(
            token => inner.SettleAsync(moduleName, claim, receipts, token),
            time,
            cancellationToken
        );

    public async ValueTask AppendAsync(
        string moduleName,
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken
    ) =>
        await PromptCancellation.RunAsync(
            token => inner.AppendAsync(moduleName, messages, token),
            time,
            cancellationToken
        );

    public async ValueTask<OutboxBacklog> BacklogAsync(string moduleName, CancellationToken cancellationToken) =>
        await PromptCancellation.RunAsync(token => inner.BacklogAsync(moduleName, token), time, cancellationToken);
}
