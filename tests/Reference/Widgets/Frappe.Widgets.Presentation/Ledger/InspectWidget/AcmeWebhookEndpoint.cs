using Frappe.Platform.Http;

namespace Frappe.Widgets.Presentation.Ledger.InspectWidget;

/// <summary>Acme tells the module, at <c>/webhooks/acme</c>, that a widget is due for inspection.</summary>
internal sealed class AcmeWebhookEndpoint : IWebhookEndpoint
{
    public string Provider => "acme";
}
