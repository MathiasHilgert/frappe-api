using Microsoft.EntityFrameworkCore;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// The platform-owned tables every module schema carries. They hold the tenant as data, are read across tenants
/// by the relay and the consumers, and are exempt from row-level security.
/// </summary>
internal static class MessagingTables
{
    public const string Outbox = "outbox_messages";
    public const string Inbox = "inbox_messages";
    public const string Watermarks = "inbox_watermarks";
    public const string WebhookInbox = "webhook_inbox";

    /// <summary>The channel a unit of work notifies after writing to an outbox.</summary>
    public const string Channel = "frappe_outbox";

    public static IReadOnlyList<string> All { get; } = [Outbox, Inbox, Watermarks, WebhookInbox];

    public static bool Owns(Type entity) =>
        entity == typeof(OutboxRow)
        || entity == typeof(InboxRow)
        || entity == typeof(InboxWatermarkRow)
        || entity == typeof(WebhookInboxRow);

    public static void Map(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxRow>(outbox =>
        {
            outbox.ToTable(Outbox);
            outbox.HasKey(row => row.Id);
            outbox.Property(row => row.Id).ValueGeneratedNever();

            // The relay scans only what is still to publish; published rows leave the index.
            outbox
                .HasIndex(row => row.Id)
                .HasDatabaseName("ix_outbox_messages_pending")
                .HasFilter("published_at IS NULL AND error IS NULL");
            outbox.HasIndex(row => row.PublishedAt).HasDatabaseName("ix_outbox_messages_published_at");

            // Only a scheduled message has a due time, and few are.
            outbox
                .HasIndex(row => row.DeliverAt)
                .HasDatabaseName("ix_outbox_messages_deliver_at")
                .HasFilter("deliver_at IS NOT NULL");
        });
        modelBuilder.Entity<InboxRow>(inbox =>
        {
            inbox.ToTable(Inbox);
            inbox.HasKey(row => new { row.Consumer, row.MessageId });
            inbox.HasIndex(row => row.ProcessedAt).HasDatabaseName("ix_inbox_messages_processed_at");
        });
        modelBuilder.Entity<InboxWatermarkRow>(watermark =>
        {
            watermark.ToTable(Watermarks);
            watermark.HasKey(row => new
            {
                row.Consumer,
                row.AggregateId,
                row.MessageType,
            });
            watermark.HasIndex(row => row.UpdatedAt).HasDatabaseName("ix_inbox_watermarks_updated_at");
        });
        modelBuilder.Entity<WebhookInboxRow>(webhook =>
        {
            // The tenant is data here too, but it is not known until the payload is processed.
            webhook.ToTable(WebhookInbox);
            webhook.HasKey(row => new { row.Provider, row.NotificationId });
            webhook
                .HasIndex(row => row.ReceivedAt, "ix_webhook_inbox_pending")
                .HasDatabaseName("ix_webhook_inbox_pending")
                .HasFilter("processed_at IS NULL AND error IS NULL");
            webhook
                .HasIndex(row => row.ReceivedAt, "ix_webhook_inbox_received_at")
                .HasDatabaseName("ix_webhook_inbox_received_at");
        });
    }
}
