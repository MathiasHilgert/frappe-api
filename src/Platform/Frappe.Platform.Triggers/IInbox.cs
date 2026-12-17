namespace Frappe.Platform.Triggers;

/// <summary>The consumer-side record of processed messages. Provided by the messaging capability.</summary>
public interface IInbox
{
    ValueTask<bool> IsProcessedAsync(InboxKey key, CancellationToken cancellationToken);

    /// <summary>
    /// Records the message inside the current unit of work, so it commits with its effects. Returns
    /// <see langword="false"/> when a concurrent delivery recorded it first: the caller rolls back.
    /// </summary>
    ValueTask<bool> RecordAsync(InboxKey key, CancellationToken cancellationToken);

    /// <summary>Records the message in its own short transaction, after the trigger's unit of work was rolled back.</summary>
    ValueTask RecordSeparatelyAsync(InboxKey key, CancellationToken cancellationToken);
}
