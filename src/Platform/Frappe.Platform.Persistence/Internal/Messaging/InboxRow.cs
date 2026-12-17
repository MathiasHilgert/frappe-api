namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>The shape of a module's inbox table: one row per (consumer, message) processed.</summary>
internal sealed class InboxRow
{
    public string Consumer { get; set; } = string.Empty;

    public string MessageId { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }

    public DateTimeOffset ProcessedAt { get; set; }
}
