namespace Frappe.Platform.Messaging.Nats;

/// <summary>What a dead-letter entry says about why it is there, next to the original message's own headers.</summary>
public static class DeadLetterHeaders
{
    public const string ErrorCode = "frappe-dlq-error-code";
    public const string Consumer = "frappe-dlq-consumer";
    public const string Subject = "frappe-dlq-subject";
    public const string Deliveries = "frappe-dlq-deliveries";
}
