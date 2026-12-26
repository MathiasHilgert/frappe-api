using Frappe.Platform.Messaging;

namespace Frappe.Platform.Persistence.Internal.Webhooks;

/// <summary>
/// The stored webhooks for a host that may stop at any moment: a database that answers nothing does not hold it up. What
/// was not committed is still in the inbox.
/// </summary>
internal sealed class PromptWebhookStore(IWebhookStore inner, TimeProvider time) : IWebhookStore
{
    public async ValueTask<int> RelayAsync(string moduleName, int batchSize, CancellationToken cancellationToken) =>
        await PromptCancellation.RunAsync(
            token => inner.RelayAsync(moduleName, batchSize, token),
            time,
            cancellationToken
        );
}
