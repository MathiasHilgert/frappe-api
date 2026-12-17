namespace Frappe.Platform.Messaging;

/// <summary>A message the platform itself writes to an outbox, outside any handler.</summary>
/// <param name="Envelope">Its metadata.</param>
/// <param name="Payload">Its serialized body.</param>
public sealed record OutboxMessage(MessageEnvelope Envelope, string Payload);
