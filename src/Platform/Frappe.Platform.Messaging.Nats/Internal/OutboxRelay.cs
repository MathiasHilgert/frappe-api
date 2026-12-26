using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.Core;
using NATS.Client.JetStream;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Publishes every module's outbox to its stream. A row is marked published only after the stream acknowledged
/// it, so a crash in between publishes it again with the same id: the stream's window and then the inbox drop it.
/// </summary>
internal sealed partial class OutboxRelay(
    NatsSession nats,
    Topology topology,
    MessageCatalog catalog,
    IOutboxStore outbox,
    IOutboxSignal signal,
    IRuntimeFaults faults,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<OutboxRelay> logger
) : BackgroundService
{
    private const string NotWhatTheContractAllows = "missing, malformed or not what the contract of the message allows";

    /// <summary>The server's code for a message above the limit of its stream.</summary>
    private const int MessageTooLarge = 10054;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(catalog.Modules.Select(module => RelayAsync(module, stoppingToken)));
    }

    /// <summary>The stream holds the message on a subject of its own and delivers it to its real one when due.</summary>
    private static string Hold(OutgoingMessage message, NatsHeaders headers, DateTimeOffset deliverAt)
    {
        headers.Add(Names.ScheduleHeader, Names.ScheduleAt(deliverAt));
        headers.Add(Names.ScheduleTargetHeader, message.Subject);

        // It may be due after the stream forgets. What the stream then delivers expires like any other.
        headers.Add(Names.TimeToLiveHeader, Names.NeverExpires);
        return Names.ScheduleSubject(message.Subject, message.Id);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A relay never stops: whatever failed, the rows are still in the outbox and the next poll publishes them."
    )]
    private async Task RelayAsync(string module, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await topology.EnsureAsync(cancellationToken);
                var claimed = await outbox.RelayAsync(module, settings.BatchSize, PublishAsync, cancellationToken);
                if (claimed < settings.BatchSize)
                    await signal.WaitAsync(settings.PollInterval, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.RelayFailed(logger, exception, module);
                await Task.Delay(settings.PollInterval, time, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async ValueTask<IReadOnlyList<OutboxReceipt>> PublishAsync(
        IReadOnlyList<OutgoingMessage> batch,
        CancellationToken cancellationToken
    )
    {
        List<OutboxReceipt> receipts = [];
        foreach (var message in batch)
        {
            if (
                !MessageEnvelope.TryRead(
                    message.Headers,
                    catalog.IsGlobal(message.Subject),
                    out var envelope,
                    out var missing
                )
            )
            {
                Log.Refused(logger, message.Id, missing);
                receipts.Add(new(message.Id, $"The attribute '{missing}' is {NotWhatTheContractAllows}."));
                continue;
            }

            if (
                message.Headers.FirstOrDefault(header => header.Value.AsSpan().ContainsAny('\r', '\n')) is
                { Key: { } broken }
            )
            {
                var reason = $"The attribute '{broken}' contains a line break, which no header can carry.";
                Log.SetAside(logger, message.Id, reason);
                receipts.Add(new(message.Id, reason));
                continue;
            }

            NatsHeaders headers = [];
            foreach (var (name, value) in message.Headers)
                headers.Add(name, value);

            var subject = message.Subject;
            if (envelope.DeliverAt is { } deliverAt)
                subject = Hold(message, headers, deliverAt);

            if (await PublishAsync(subject, message, headers, cancellationToken) is { } refusal)
            {
                // It would fail the same way forever, and hold back every message of the module behind it.
                Log.SetAside(logger, message.Id, refusal);
                receipts.Add(new(message.Id, refusal));
                continue;
            }

            await faults.AtAsync(
                FaultPoint.RelayAfterStreamAck,
                message.Headers.GetValueOrDefault(MessageHeaders.TenantId, string.Empty),
                message.Id,
                cancellationToken
            );
            receipts.Add(new(message.Id, Refusal: null));
        }

        return receipts;
    }

    /// <summary>
    /// Why the stream can never take this message; <see langword="null"/> when it took it. Any other failure says
    /// something about the stream, not about the message, so it throws and the batch is published again.
    /// </summary>
    private async ValueTask<string?> PublishAsync(
        string subject,
        OutgoingMessage message,
        NatsHeaders headers,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var acknowledgement = await nats.JetStream.PublishAsync(
                subject,
                Encoding.UTF8.GetBytes(message.Payload),
                opts: new NatsJSPubOpts { MsgId = message.Id },
                headers: headers,
                cancellationToken: cancellationToken
            );
            return acknowledgement.Error switch
            {
                null => null,
                { ErrCode: MessageTooLarge } error => error.Description,
                { } error => throw new NatsJSApiException(error),
            };
        }
        catch (NatsPayloadTooLargeException exception)
        {
            return exception.Message;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The outbox relay of {Module} failed; it retries on the next poll."
        )]
        public static partial void RelayFailed(ILogger logger, Exception exception, string module);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "Refused to publish message {MessageId}: the attribute {Attribute} is missing, malformed or not what its contract allows."
        )]
        public static partial void Refused(ILogger logger, string messageId, string attribute);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "Message {MessageId} can never be published and was set aside: {Reason}"
        )]
        public static partial void SetAside(ILogger logger, string messageId, string reason);
    }
}
