namespace Frappe.Platform.Messaging;

/// <summary>What a module's outbox has not published.</summary>
/// <param name="OldestWaiting">When the oldest message the relay will still publish was written; none waits when <see langword="null"/>.</param>
/// <param name="Refused">How many messages can never be published and wait for a person.</param>
public sealed record OutboxBacklog(DateTimeOffset? OldestWaiting, long Refused);
