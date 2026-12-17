namespace Frappe.Platform.Application.Abstractions.Webhooks;

/// <summary>
/// Tells whether a webhook really comes from its provider. The Infrastructure adapter of the module knows the
/// provider's signature format; nothing else does.
/// </summary>
public interface IWebhookVerifier
{
    /// <summary>The provider, as it appears in the route: <c>/webhooks/&lt;provider&gt;</c>.</summary>
    string Provider { get; }

    /// <summary>Checks the signature of a delivery and reads the provider's id of the notification.</summary>
    ValueTask<WebhookVerification> VerifyAsync(WebhookDelivery delivery, CancellationToken cancellationToken);
}
