using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Measures, every few seconds, how long messages have been waiting in each outbox, for each consumer
/// and in each dead-letter stream.
/// </summary>
internal sealed partial class BacklogMonitor(
    NatsSession nats,
    Topology topology,
    MessageCatalog catalog,
    IOutboxStore outbox,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<BacklogMonitor> logger
) : BackgroundService
{
    /// <summary>When the stream took a message that is read by its sequence.</summary>
    private const string TimeHeader = "Nats-Time-Stamp";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.BacklogInterval, time);
        try
        {
            do
            {
                if (await MeasureAllAsync(stoppingToken))
                    BacklogTelemetry.RecordMeasured(time.GetUtcNow());
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host stops.
        }
    }

    /// <summary>When the stream took the oldest message a consumer has not settled.</summary>
    /// <returns><see langword="null"/> when the stream has already forgotten it: the answer then has no time.</returns>
    private static async Task<DateTimeOffset?> OldestOwedAsync(
        INatsJSStream stream,
        ConsumerInfo consumer,
        string subject,
        CancellationToken cancellationToken
    )
    {
        var owed = await stream.GetDirectAsync<byte[]>(
            new StreamMsgGetRequest { Seq = consumer.AckFloor.StreamSeq + 1, NextBySubj = subject },
            cancellationToken: cancellationToken
        );
        return owed.Headers?[TimeHeader].ToString() is { Length: > 0 } stored
            ? DateTimeOffset.Parse(stored, CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>Whatever cannot be measured does not hide the rest.</summary>
    /// <returns>Whether everything was measured.</returns>
    private async Task<bool> MeasureAllAsync(CancellationToken cancellationToken)
    {
        if (!await TryAsync(() => topology.EnsureAsync(cancellationToken), cancellationToken))
            return false;

        var isComplete = true;
        foreach (var module in catalog.Modules)
        {
            isComplete &= await TryAsync(() => MeasureOutboxAsync(module, cancellationToken), cancellationToken);
            isComplete &= await TryAsync(() => MeasureDeadLettersAsync(module, cancellationToken), cancellationToken);
        }

        foreach (
            var stream in catalog.Subscribers.GroupBy(subscriber => subscriber.Message.Module, StringComparer.Ordinal)
        )
            isComplete &= await TryAsync(() => MeasureConsumersAsync(stream, cancellationToken), cancellationToken);

        return isComplete;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A measure that cannot be taken now is taken on the next tick; an alert says when none is taken for minutes."
    )]
    private async Task<bool> TryAsync(Func<Task> measure, CancellationToken cancellationToken)
    {
        try
        {
            await measure();
            return true;
        }
        // Whatever else fails while the host stops is no reason for it to end with an error.
        catch (Exception exception)
            when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            Log.NotMeasured(logger, exception);
            return false;
        }
    }

    private async Task MeasureOutboxAsync(string module, CancellationToken cancellationToken)
    {
        var backlog = await outbox.BacklogAsync(module, cancellationToken);
        BacklogTelemetry.RecordOutbox(
            module,
            backlog.OldestWaiting is { } since ? time.GetUtcNow() - since : TimeSpan.Zero,
            backlog.Refused
        );
    }

    private async Task MeasureDeadLettersAsync(string module, CancellationToken cancellationToken)
    {
        var stream = await nats.JetStream.GetStreamAsync(
            Names.DeadLetterStream(module),
            cancellationToken: cancellationToken
        );
        var state = stream.Info.State;
        var oldest =
            state.Messages > 0 && state.FirstTs is { } first
                ? time.GetUtcNow() - DateTimeOffset.Parse(first, CultureInfo.InvariantCulture)
                : TimeSpan.Zero;
        BacklogTelemetry.RecordDeadLetters(module, state.Messages, oldest);
    }

    /// <summary>
    /// The stream forgets a message whether it was read or not, so a consumer that falls behind has to be seen long
    /// before that. What it is still retrying counts as well: nothing is settled past the first message it owes.
    /// </summary>
    private async Task MeasureConsumersAsync(
        IGrouping<string, SubscriberDescriptor> subscribers,
        CancellationToken cancellationToken
    )
    {
        var stream = await nats.JetStream.GetStreamAsync(
            Names.Stream(subscribers.Key),
            cancellationToken: cancellationToken
        );
        var byName = subscribers.ToDictionary(subscriber => subscriber.Consumer, StringComparer.Ordinal);
        await foreach (var consumer in stream.ListConsumersAsync(cancellationToken))
        {
            // A consumer nobody declares any more owes nothing.
            if (!byName.TryGetValue(consumer.Info.Name, out var subscriber))
                continue;

            var oldest = consumer.Info is { NumPending: 0, NumAckPending: 0 }
                ? null
                : await OldestOwedAsync(stream, consumer.Info, subscriber.Message.Subject, cancellationToken);
            BacklogTelemetry.RecordConsumer(
                subscriber.Module,
                subscriber.Consumer,
                oldest is { } since ? time.GetUtcNow() - since : TimeSpan.Zero
            );
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Warning, Message = "The messaging backlog could not be measured.")]
        public static partial void NotMeasured(ILogger logger, Exception exception);
    }
}
