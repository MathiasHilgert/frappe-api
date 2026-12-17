namespace Frappe.Platform.Triggers;

/// <summary>
/// The webhook inbox of a module: verified payloads, encrypted, waiting to be processed. Provided by the
/// persistence capability.
/// </summary>
public interface IWebhookInbox
{
    /// <summary>
    /// Stores a verified payload. Returns <see langword="false"/> when the provider already delivered this
    /// notification: nothing is stored twice.
    /// </summary>
    ValueTask<bool> StoreAsync(
        WebhookNotification notification,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken
    );
}
