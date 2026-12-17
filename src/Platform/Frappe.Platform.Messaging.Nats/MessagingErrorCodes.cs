using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Nats;

/// <summary>The error codes the runtime itself gives a message it could not process.</summary>
public static class MessagingErrorCodes
{
    public const string MalformedEnvelope = "platform.messaging.malformed_envelope";
    public const string MalformedPayload = "platform.messaging.malformed_payload";
    public const string UnexpectedException = "platform.messaging.unexpected_exception";
    public const string MaxDeliveries = "platform.messaging.max_deliveries";
    public const string Denied = "platform.messaging.denied";

    /// <summary>
    /// Only the platform decides what is transient: an error is retried when the platform raised it, never
    /// because of what a module's error looks like.
    /// </summary>
    public static bool IsTransient(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.StartsWith("platform.", StringComparison.Ordinal)
            && code is not (MalformedEnvelope or MalformedPayload or Denied or PlatformErrors.KeyRetentionExceededCode);
    }
}
