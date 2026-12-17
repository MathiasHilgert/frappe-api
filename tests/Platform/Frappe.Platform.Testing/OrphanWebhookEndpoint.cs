using Frappe.Platform.Http;

namespace Frappe.Platform.Testing;

/// <summary>
/// A webhook endpoint whose provider has no verifier anywhere. A test lists this assembly as a module to see
/// the host refuse to start.
/// </summary>
public sealed class OrphanWebhookEndpoint : IWebhookEndpoint
{
    public string Provider => "orphan";
}
