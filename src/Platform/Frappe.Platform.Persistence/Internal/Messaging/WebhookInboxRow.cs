namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// The shape of a module's webhook inbox: one row per notification a provider delivered. The payload is
/// deleted once processed; the row stays for deduplication until the cleanup job removes it.
/// </summary>
internal sealed class WebhookInboxRow
{
    public string Provider { get; set; } = string.Empty;

    public string NotificationId { get; set; } = string.Empty;

    /// <summary>The tenant the notification turned out to belong to; unknown until the payload is processed.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>The encrypted payload; <see langword="null"/> after processing.</summary>
    public byte[]? Payload { get; set; }

    /// <summary>The id of the key the payload is encrypted with.</summary>
    public string? KeyId { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    /// <summary>Why the payload could not be translated. Such a row keeps its payload and is never retried.</summary>
    public string? Error { get; set; }
}
