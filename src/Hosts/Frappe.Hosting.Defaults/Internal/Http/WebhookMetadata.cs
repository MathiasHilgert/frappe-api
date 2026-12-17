namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Marks the route of a provider webhook: it is authenticated by its signature, never by a session.</summary>
internal sealed record WebhookMetadata(string Module, string Provider);
