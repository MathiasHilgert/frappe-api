namespace Frappe.Platform.Messaging.Nats.Internal;

internal sealed class NoFaults : IRuntimeFaults
{
    public ValueTask AtAsync(
        FaultPoint point,
        string tenantId,
        string messageId,
        CancellationToken cancellationToken
    ) => ValueTask.CompletedTask;
}
