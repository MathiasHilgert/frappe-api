using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.JetStream;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Handles one delivery: runs the subscriber through the trigger pipeline and turns its outcome into an
/// acknowledgement. Only the platform decides what is retried.
/// </summary>
internal sealed partial class MessageProcessor(
    ITriggerPipeline pipeline,
    IRuntimeFaults faults,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<MessageProcessor> logger
)
{
    private readonly ConcurrentDictionary<Type, ISubscriberInvoker> _invokers = new();

    public async Task ProcessAsync(
        SubscriberDescriptor subscriber,
        INatsJSMsg<byte[]> delivery,
        CancellationToken cancellationToken
    )
    {
        // Header names differ by case between clients, and a name sent twice must not stop the consumer.
        Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
        foreach (var header in delivery.Headers ?? [])
            headers[header.Key] = header.Value.ToString();

        if (!MessageEnvelope.TryRead(headers, subscriber.Message.IsGlobal, out var envelope, out _))
        {
            await SettleAsync(
                subscriber,
                delivery,
                messageId: null,
                Disposition.Terminate(MessagingErrorCodes.MalformedEnvelope)
            );
            return;
        }

        Disposition disposition;
        using (var handling = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            var progress = KeepAliveAsync(delivery, handling.Token);
            try
            {
                disposition = await HandleAsync(
                    subscriber,
                    delivery,
                    envelope,
                    headers.ContainsKey(MessageHeaders.Replay),
                    cancellationToken
                );
            }
            finally
            {
                await handling.CancelAsync();
                await progress.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        if (disposition.Kind == DispositionKind.Ack)
            await faults.AtAsync(
                FaultPoint.ConsumerAfterCommit,
                envelope.TenantId?.ToString() ?? string.Empty,
                envelope.Id,
                cancellationToken
            );

        await SettleAsync(subscriber, delivery, envelope.Id, disposition);
    }

    /// <summary>What an outcome of the trigger pipeline means for the delivery.</summary>
    internal static Disposition Read(SubscriberDescriptor subscriber, TriggerOutcome<Result> outcome)
    {
        switch (outcome.Status)
        {
            case TriggerStatus.Succeeded or TriggerStatus.AlreadyHandled or TriggerStatus.Duplicate:
                return Disposition.Ack;
            case TriggerStatus.Failed:
                var code = outcome.Error?.Code ?? outcome.Value?.Error.Code ?? MessagingErrorCodes.UnexpectedException;
                var isTransient = MessagingErrorCodes.IsTransient(code) && !subscriber.FinalCodes.Contains(code);
                return isTransient || subscriber.RetryCodes.Contains(code)
                    ? Disposition.Retry(code)
                    : Disposition.Terminate(code);
            default:
                return Disposition.Terminate(MessagingErrorCodes.Denied);
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "An unexpected exception is a transient failure by definition: it is logged and the message is retried."
    )]
    private async Task<Disposition> HandleAsync(
        SubscriberDescriptor subscriber,
        INatsJSMsg<byte[]> delivery,
        MessageEnvelope envelope,
        bool isReplay,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var invoker = _invokers.GetOrAdd(subscriber.Message.ClrType, type =>
                (ISubscriberInvoker)Activator.CreateInstance(typeof(SubscriberInvoker<>).MakeGenericType(type))!
            );
            var outcome = await invoker.InvokeAsync(
                pipeline,
                subscriber,
                envelope,
                delivery.Data,
                isReplay,
                cancellationToken
            );
            if (outcome.Status == TriggerStatus.AlreadyHandled)
                Log.AlreadyHandled(logger, subscriber.Consumer, envelope.Id);

            return Read(subscriber, outcome);
        }
        catch (JsonException exception)
        {
            Log.Malformed(logger, exception, subscriber.Consumer, envelope.Id);
            return Disposition.Terminate(MessagingErrorCodes.MalformedPayload);
        }
        catch (Exception exception)
        {
            Log.Failed(logger, exception, subscriber.Consumer, envelope.Id);
            return Disposition.Retry(MessagingErrorCodes.UnexpectedException);
        }
    }

    /// <summary>
    /// A retry is a delayed negative acknowledgement. On the last delivery there is no later one, so the message
    /// is terminated with its error code and the dead-letter entry says why it is there.
    /// </summary>
    private async Task SettleAsync(
        SubscriberDescriptor subscriber,
        INatsJSMsg<byte[]> delivery,
        string? messageId,
        Disposition disposition
    )
    {
        var settings = options.Value;
        var delivered = (int)(delivery.Metadata?.NumDelivered ?? 1);
        switch (disposition.Kind)
        {
            case DispositionKind.Ack:
                await delivery.AckAsync();
                break;
            case DispositionKind.Retry when delivered < settings.MaxDeliver:
                var delay = settings.RetrySchedule[Math.Min(delivered, settings.RetrySchedule.Count) - 1];
                Log.Retrying(logger, subscriber.Consumer, messageId, disposition.ErrorCode, delivered, delay);
                await delivery.NakAsync(new AckOpts { NakDelay = delay });
                break;
            default:
                Log.Terminated(logger, subscriber.Consumer, messageId, disposition.ErrorCode, delivered);
                await delivery.AckTerminateAsync(new AckOpts { TerminateReason = disposition.ErrorCode });
                break;
        }
    }

    /// <summary>A long handler tells the server it is still working, so the message is not redelivered meanwhile.</summary>
    private async Task KeepAliveAsync(INatsJSMsg<byte[]> delivery, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.Value.AckWait / 3, time);
        while (await timer.WaitForNextTickAsync(cancellationToken))
            await delivery.AckProgressAsync(cancellationToken: cancellationToken);
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Debug, Message = "{Consumer} had already handled message {MessageId}.")]
        public static partial void AlreadyHandled(ILogger logger, string consumer, string messageId);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Consumer} cannot read the payload of message {MessageId}.")]
        public static partial void Malformed(ILogger logger, Exception exception, string consumer, string messageId);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Consumer} failed unexpectedly on message {MessageId}.")]
        public static partial void Failed(ILogger logger, Exception exception, string consumer, string messageId);

        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "{Consumer} retries message {MessageId} after {ErrorCode}: delivery {Delivered}, next in {Delay}."
        )]
        public static partial void Retrying(
            ILogger logger,
            string consumer,
            string? messageId,
            string? errorCode,
            int delivered,
            TimeSpan delay
        );

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "{Consumer} terminated message {MessageId} with {ErrorCode} after {Delivered} deliveries; it goes to the dead-letter queue."
        )]
        public static partial void Terminated(
            ILogger logger,
            string consumer,
            string? messageId,
            string? errorCode,
            int delivered
        );
    }
}
