namespace Frappe.Platform.Messaging;

/// <summary>A module's webhook inbox as a queue of work. Provided by the persistence capability.</summary>
public interface IWebhookStore
{
    /// <summary>
    /// Claims up to <paramref name="batchSize"/> stored webhooks that no other host holds and turns each into a
    /// message in the module's outbox. The message, the tenant and the deletion of the payload commit together, so
    /// a webhook becomes exactly one message. One that cannot be translated is marked and blocks no other.
    /// </summary>
    /// <returns>The number of webhooks claimed.</returns>
    ValueTask<int> RelayAsync(string moduleName, int batchSize, CancellationToken cancellationToken);
}
