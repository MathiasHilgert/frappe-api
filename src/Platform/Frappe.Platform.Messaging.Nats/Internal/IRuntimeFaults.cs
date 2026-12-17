namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>Lets the fault-injection suite crash the runtime at an exact point. Does nothing outside tests.</summary>
internal interface IRuntimeFaults
{
    ValueTask AtAsync(FaultPoint point, string tenantId, string messageId, CancellationToken cancellationToken);
}
