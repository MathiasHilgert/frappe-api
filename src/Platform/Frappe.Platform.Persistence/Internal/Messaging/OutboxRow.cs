namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>The shape of a module's outbox table. Rows are written and read with SQL; this type only maps the table.</summary>
internal sealed class OutboxRow
{
    public Guid Id { get; set; }

    public Guid? TenantId { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public string? CorrelationId { get; set; }

    public string? CausationId { get; set; }

    public string? TraceParent { get; set; }

    public string? AggregateId { get; set; }

    public long? AggregateVersion { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>When a scheduled message is due. The relay still publishes it at once: the stream holds it.</summary>
    public DateTimeOffset? DeliverAt { get; set; }

    public string? Locale { get; set; }

    /// <summary>Who started the work, by kind and id: never a name.</summary>
    public string? InitiatorType { get; set; }

    public string? InitiatorId { get; set; }

    /// <summary>Until when only the relay that claimed the row publishes it. A relay that dies leaves it to expire.</summary>
    public DateTimeOffset? ClaimedUntil { get; set; }

    /// <summary>The claim the row is under: a relay that comes back late finds another one, and changes nothing.</summary>
    public Guid? ClaimId { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Why the relay refused to publish the row. A refused row is never retried.</summary>
    public string? Error { get; set; }
}
