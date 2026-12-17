namespace Frappe.Platform.Application.Abstractions.Webhooks;

/// <summary>
/// Turns a provider's stored payload into a message of the module. The Infrastructure adapter of the module knows
/// the provider's types; they never leave it.
/// </summary>
public interface IWebhookTranslator
{
    /// <summary>The provider, as it appears in the route: <c>/webhooks/&lt;provider&gt;</c>.</summary>
    string Provider { get; }

    /// <summary>
    /// Reads the payload, in memory: database rows are locked meanwhile, so it never calls the provider. Work that
    /// needs the provider belongs to the subscriber of the message. The text of an exception or a refusal is
    /// logged, so it never quotes the payload.
    /// </summary>
    WebhookTranslation Translate(ReadOnlySpan<byte> payload);
}
