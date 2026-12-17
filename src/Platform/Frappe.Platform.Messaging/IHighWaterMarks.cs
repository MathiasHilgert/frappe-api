namespace Frappe.Platform.Messaging;

/// <summary>The high-water marks behind <see cref="LatestStateOnlyAttribute"/>, kept in the consumer's unit of work.</summary>
public interface IHighWaterMarks
{
    /// <summary>
    /// Raises the mark of (consumer, aggregate, message type) to <paramref name="version"/>. Returns
    /// <see langword="false"/> when the mark is already strictly higher: the message is stale.
    /// </summary>
    ValueTask<bool> TryAdvanceAsync(
        SubscriberDescriptor subscriber,
        string aggregateId,
        long version,
        CancellationToken cancellationToken
    );
}
