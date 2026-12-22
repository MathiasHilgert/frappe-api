using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Widgets.Application.Technicians.NameBackup;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>An adapter that makes a message of no tenant out of a webhook, which is always of one.</summary>
internal sealed class GlobalTranslator : IWebhookTranslator
{
    public const string ProviderName = "global";

    public string Provider => ProviderName;

    public WebhookTranslation Translate(ReadOnlySpan<byte> payload) =>
        WebhookTranslation.For(
            new TenantId(Guid.CreateVersion7()),
            new BackupNamedNotification(Guid.CreateVersion7(), Guid.CreateVersion7())
        );
}
