namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>The highest aggregate version a latest-state-only consumer has processed, per aggregate and message type.</summary>
internal sealed class InboxWatermarkRow
{
    public string Consumer { get; set; } = string.Empty;

    public string AggregateId { get; set; } = string.Empty;

    public string MessageType { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }

    public long Version { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
