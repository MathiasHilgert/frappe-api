namespace Frappe.Platform.Messaging;

/// <summary>The header names of the envelope: CloudEvents attributes with the binary-mode <c>ce-</c> prefix.</summary>
public static class MessageHeaders
{
    public const string SpecVersion = "ce-specversion";
    public const string Id = "ce-id";
    public const string Source = "ce-source";
    public const string Type = "ce-type";
    public const string Time = "ce-time";
    public const string TenantId = "ce-tenantid";
    public const string CorrelationId = "ce-correlationid";
    public const string CausationId = "ce-causationid";
    public const string TraceParent = "ce-traceparent";
    public const string AggregateId = "ce-aggregateid";
    public const string AggregateVersion = "ce-aggregateversion";
    public const string ExpiresAt = "ce-expiresat";
    public const string DeliverAt = "ce-deliverat";
    public const string Locale = "ce-locale";
    public const string InitiatorType = "ce-initiatortype";
    public const string InitiatorId = "ce-initiatorid";

    /// <summary>Set on a message replayed from a dead-letter queue: it bypasses the latest-state check.</summary>
    public const string Replay = "frappe-replay";

    /// <summary>
    /// The attributes without which the relay refuses to publish and a consumer refuses to process. The tenant is
    /// one more for every message whose contract is not global, and is refused on one whose contract is.
    /// </summary>
    public static IReadOnlyList<string> Required { get; } = [Id, Source, Type, Time, CorrelationId];
}
