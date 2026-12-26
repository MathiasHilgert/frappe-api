namespace Frappe.Platform.Messaging;

/// <summary>A module's outbox as the relay sees it. Provided by the persistence capability.</summary>
public interface IOutboxStore
{
    /// <summary>
    /// Claims up to <paramref name="batchSize"/> unpublished rows that no other relay holds, hands them to
    /// <paramref name="publish"/> and marks the acknowledged ones published, all in one transaction. A row whose
    /// receipt is missing stays unpublished and is claimed again.
    /// </summary>
    /// <returns>The number of rows claimed.</returns>
    ValueTask<int> RelayAsync(
        string moduleName,
        int batchSize,
        Func<IReadOnlyList<OutgoingMessage>, CancellationToken, ValueTask<IReadOnlyList<OutboxReceipt>>> publish,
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
