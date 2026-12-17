using Frappe.Platform.Messaging;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>A message on its way into the outbox of one module schema.</summary>
internal sealed record OutboxEntry(string Schema, MessageEnvelope Envelope, string Payload);
