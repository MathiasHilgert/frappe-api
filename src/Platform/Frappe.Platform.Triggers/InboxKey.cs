namespace Frappe.Platform.Triggers;

/// <summary>A processed message, per consumer: different consumers of one message never deduplicate each other.</summary>
/// <param name="Module">The consuming module, whose schema holds the inbox.</param>
/// <param name="Consumer">The durable name of the consumer.</param>
/// <param name="MessageId">The id of the message.</param>
public readonly record struct InboxKey(string Module, string Consumer, string MessageId);
