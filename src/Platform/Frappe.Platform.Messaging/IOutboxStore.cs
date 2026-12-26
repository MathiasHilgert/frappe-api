namespace Frappe.Platform.Messaging;

/// <summary>A module's outbox as the relay sees it. Provided by the persistence capability.</summary>
public interface IOutboxStore
{
    /// <summary>
    /// Claims up to <paramref name="batchSize"/> unpublished rows that no other relay holds. The claim outlives the
    /// call, so nothing of the database is held while the messages are published. It ends with
    /// <see cref="SettleAsync"/>, or alone after <paramref name="lease"/> when the relay died.
    /// </summary>
    ValueTask<OutboxClaim> ClaimAsync(
        string moduleName,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Ends a claim: marks the rows that have a receipt and gives the rest back, to be claimed again at once. It
    /// changes no row that another relay claimed meanwhile.
    /// </summary>
    ValueTask SettleAsync(
        string moduleName,
        OutboxClaim claim,
        IReadOnlyCollection<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Writes messages to a module's outbox in one transaction. One whose id is already there is left alone, so
    /// work that runs twice with the same ids writes once.
    /// </summary>
    ValueTask AppendAsync(
        string moduleName,
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken
    );

    /// <summary>What a module's outbox has not published, with the refused apart: one alone would hide a relay that stops.</summary>
    ValueTask<OutboxBacklog> BacklogAsync(string moduleName, CancellationToken cancellationToken);
}
