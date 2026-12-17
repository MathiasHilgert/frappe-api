using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Nats.Internal;

internal interface ISubscriberInvoker
{
    /// <summary>Runs a subscriber over one delivery through the trigger pipeline.</summary>
    ValueTask<TriggerOutcome<Result>> InvokeAsync(
        ITriggerPipeline pipeline,
        SubscriberDescriptor subscriber,
        MessageEnvelope envelope,
        ReadOnlyMemory<byte> payload,
        bool isReplay,
        CancellationToken cancellationToken
    );
}
