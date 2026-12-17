using Frappe.Platform.Application.Abstractions.Webhooks;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>An adapter whose messages cannot be written to the outbox.</summary>
internal sealed class UnserializableTranslator : IWebhookTranslator
{
    public const string ProviderName = "unserializable";

    public string Provider => ProviderName;

    public WebhookTranslation Translate(ReadOnlySpan<byte> payload) =>
        WebhookTranslation.For(new TenantId(Guid.CreateVersion7()), new UnserializableMessage());
}
