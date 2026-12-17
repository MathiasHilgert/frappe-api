namespace Frappe.Platform.Messaging;

/// <summary>A row of a module's outbox, waiting to be published.</summary>
/// <param name="Id">The message id, which is also the deduplication id on the stream.</param>
/// <param name="Subject">The subject to publish to.</param>
/// <param name="Headers">The envelope as headers. An attribute the row lacks is absent.</param>
/// <param name="Payload">The payload as JSON.</param>
public sealed record OutgoingMessage(
    string Id,
    string Subject,
    IReadOnlyDictionary<string, string> Headers,
    string Payload
);
