namespace Frappe.Platform.Messaging;

/// <summary>What happened to one outbox row of a batch.</summary>
/// <param name="Id">The message id.</param>
/// <param name="Refusal">Why the relay refused to publish it; <see langword="null"/> when the stream acknowledged it.</param>
public readonly record struct OutboxReceipt(string Id, string? Refusal);
