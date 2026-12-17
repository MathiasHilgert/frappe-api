using System.Globalization;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Widgets.Application.Ledger.InspectWidget;

namespace Frappe.Widgets.Infrastructure.Acme;

/// <summary>Reads the tenant and the widget from the external reference, which Acme returns as it was given.</summary>
internal sealed class AcmeWebhookTranslator : IWebhookTranslator
{
    public const string InspectionDue = "inspection.due";

    public string Provider => "acme";

    public WebhookTranslation Translate(ReadOnlySpan<byte> payload)
    {
        var notification = JsonSerializer.Deserialize<AcmeNotification>(payload, JsonSerializerOptions.Web);
        if (notification?.Event is not { } happened)
            return WebhookTranslation.Refused("The notification names no event.");

        // Acme sends every event it has to the same address.
        if (!string.Equals(happened, InspectionDue, StringComparison.Ordinal))
            return WebhookTranslation.Ignored;

        if (
            notification.Reference?.Split(':') is [var tenantText, var widgetText]
            && TenantId.TryParse(tenantText, CultureInfo.InvariantCulture, out var tenant)
            && Guid.TryParse(widgetText, CultureInfo.InvariantCulture, out var widget)
        )
            return WebhookTranslation.For(tenant, new WidgetInspectionRequested(widget));

        return WebhookTranslation.Refused("The external reference is not one this module gave.");
    }
}
