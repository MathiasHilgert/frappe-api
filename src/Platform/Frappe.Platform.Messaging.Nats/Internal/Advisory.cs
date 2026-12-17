using System.Text.Json.Serialization;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>What JetStream says when a consumer gives up on a message: terminated, or out of deliveries.</summary>
internal sealed record Advisory(
    [property: JsonPropertyName("stream")] string Stream,
    [property: JsonPropertyName("consumer")] string Consumer,
    [property: JsonPropertyName("stream_seq")] ulong StreamSequence,
    [property: JsonPropertyName("deliveries")] long Deliveries,
    [property: JsonPropertyName("reason")] string? Reason
);
