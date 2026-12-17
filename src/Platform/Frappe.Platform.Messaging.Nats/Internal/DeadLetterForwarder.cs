using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// JetStream has no dead-letter queue. This reads the advisories the server raises when a consumer gives up on a
/// message and copies the original from its stream into the consuming module's dead-letter stream, with the
/// error code. Dead letters never go to the database.
/// </summary>
internal sealed partial class DeadLetterForwarder(
    NatsSession nats,
    Topology topology,
    MessageCatalog catalog,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<DeadLetterForwarder> logger
) : BackgroundService
{
    private const int NotFound = 404;
    private const string ServerHeaderPrefix = "Nats-";

    // A message read by sequence arrives on a reply subject; the server names its real one here.
    private const string OriginalSubjectHeader = "Nats-Subject";

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The forwarder never stops: an advisory it could not handle stays in its stream and is read again."
    )]
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await topology.EnsureAsync(stoppingToken);
                var consumer = await nats.JetStream.GetConsumerAsync(
                    Names.AdvisoryStream,
                    Names.ForwarderConsumer,
                    stoppingToken
                );
                await foreach (var advisory in consumer.ConsumeAsync<byte[]>(cancellationToken: stoppingToken))
                {
                    await ForwardAsync(advisory, stoppingToken);
                    await advisory.AckAsync(cancellationToken: stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.ForwarderFailed(logger, exception);
                await Task.Delay(options.Value.PollInterval, time, stoppingToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task ForwardAsync(INatsJSMsg<byte[]> delivery, CancellationToken cancellationToken)
    {
        var advisory = JsonSerializer.Deserialize<Advisory>(delivery.Data);
        var subscriber = catalog.Subscribers.FirstOrDefault(candidate =>
            string.Equals(candidate.Consumer, advisory?.Consumer, StringComparison.Ordinal)
        );
        if (advisory is null || subscriber is null)
            return;

        NatsMsg<byte[]> original;
        try
        {
            var stream = await nats.JetStream.GetStreamAsync(advisory.Stream, cancellationToken: cancellationToken);
            original = await stream.GetDirectAsync<byte[]>(
                new StreamMsgGetRequest { Seq = advisory.StreamSequence },
                cancellationToken: cancellationToken
            );
        }
        catch (NatsJSApiException exception) when (exception.Error.Code == NotFound)
        {
            Log.OriginalGone(logger, advisory.Consumer, advisory.StreamSequence);
            return;
        }

        NatsHeaders headers = [];
        // Headers the server adds or reads (the original's deduplication id among them) stay behind.
        foreach (var (name, value) in original.Headers ?? [])
        {
            if (!name.StartsWith(ServerHeaderPrefix, StringComparison.OrdinalIgnoreCase))
                headers[name] = value;
        }

        // A terminated message carries the error code as its reason; one that ran out of deliveries carries none.
        headers[DeadLetterHeaders.ErrorCode] = string.IsNullOrEmpty(advisory.Reason)
            ? MessagingErrorCodes.MaxDeliveries
            : advisory.Reason;
        headers[DeadLetterHeaders.Consumer] = advisory.Consumer;
        headers[DeadLetterHeaders.Subject] = original.Headers?[OriginalSubjectHeader].ToString() ?? original.Subject;
        headers[DeadLetterHeaders.Deliveries] = advisory.Deliveries.ToString(CultureInfo.InvariantCulture);

        var acknowledgement = await nats.JetStream.PublishAsync(
            Names.DeadLetterSubject(subscriber.Module),
            original.Data,
            opts: new NatsJSPubOpts { MsgId = $"{advisory.Consumer}:{advisory.StreamSequence}" },
            headers: headers,
            cancellationToken: cancellationToken
        );
        if (acknowledgement.Error is { } error)
            throw new NatsJSApiException(error);

        BacklogTelemetry.RecordDeadLettered(subscriber.Module, advisory.Consumer);
        Log.DeadLettered(logger, advisory.Consumer, headers[DeadLetterHeaders.ErrorCode].ToString());
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Error, Message = "The dead-letter forwarder failed; it resumes shortly.")]
        public static partial void ForwarderFailed(ILogger logger, Exception exception);

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "The message {Sequence} that {Consumer} gave up on is no longer in its stream; nothing was dead-lettered."
        )]
        public static partial void OriginalGone(ILogger logger, string consumer, ulong sequence);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Dead-lettered a message of {Consumer} with {ErrorCode}.")]
        public static partial void DeadLettered(ILogger logger, string consumer, string errorCode);
    }
}
