using System.Text.Json;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Messaging.Nats.Internal;

internal sealed class SubscriberInvoker<T> : ISubscriberInvoker
    where T : class
{
    public ValueTask<TriggerOutcome<Result>> InvokeAsync(
        ITriggerPipeline pipeline,
        SubscriberDescriptor subscriber,
        MessageEnvelope envelope,
        ReadOnlyMemory<byte> payload,
        bool isReplay,
        CancellationToken cancellationToken
    )
    {
        var message =
            MessageJson.Deserialize(payload.Span, typeof(T)) as T
            ?? throw new JsonException("The payload is the JSON literal null.");
        var invocation = new TriggerInvocation
        {
            Descriptor = subscriber.Trigger,
            Principal = new SystemPrincipal(envelope.TenantId),
            MessageId = envelope.Id,
            CorrelationId = envelope.CorrelationId,
            Initiator = envelope.Initiator,
            TraceParent = envelope.TraceParent,
            Locale = envelope.Locale,
            // A scheduled message is as old as its due time: nobody could have handled it before.
            SentAt = envelope.DeliverAt is { } due && due > envelope.Time ? due : envelope.Time,
            ExpiresAt = envelope.ExpiresAt,
        };

        return pipeline.RunAsync(
            invocation,
            async (scope, token) =>
            {
                if (await IsStaleAsync(scope.Services, subscriber, envelope, isReplay, token))
                    return Result.Success;

                var instance = (ISubscriber<T>)ActivatorUtilities.CreateInstance(scope.Services, subscriber.Subscriber);
                return await instance.Handle(new IncomingMessage<T>(message, envelope, scope.IsExpired), token);
            },
            result => TriggerVerdict.Of(result),
            cancellationToken
        );
    }

    /// <summary>
    /// The latest-state check. The mark moves in the subscriber's unit of work, so it commits with the effects.
    /// A replayed message and a message without an aggregate version are always processed.
    /// </summary>
    private static async ValueTask<bool> IsStaleAsync(
        IServiceProvider services,
        SubscriberDescriptor subscriber,
        MessageEnvelope envelope,
        bool isReplay,
        CancellationToken cancellationToken
    )
    {
        if (
            !subscriber.LatestStateOnly
            || isReplay
            || envelope is not { AggregateId: { } aggregate, AggregateVersion: { } version }
        )
            return false;

        var marks = services.GetRequiredService<IHighWaterMarks>();
        return !await marks.TryAdvanceAsync(subscriber, aggregate, version, cancellationToken);
    }
}
