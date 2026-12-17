namespace Frappe.Platform.Http;

/// <summary>
/// A provider's webhook, received at <c>/webhooks/&lt;provider&gt;</c>, outside every tenant: the tenant is not
/// known until the payload is processed. The class is named <c>&lt;Provider&gt;WebhookEndpoint</c> and lives in
/// the folder of the use case it feeds. The platform verifies the signature, stores the payload and answers;
/// the class only says which provider it is.
/// </summary>
public interface IWebhookEndpoint
{
    /// <summary>The provider in lowercase kebab-case: <c>acme</c>, <c>mercado-pago</c>.</summary>
    string Provider { get; }
}
