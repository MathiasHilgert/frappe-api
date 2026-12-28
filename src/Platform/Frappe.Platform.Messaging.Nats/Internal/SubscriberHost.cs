using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.JetStream;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Runs one durable pull consumer per subscriber, and takes a message only when there is room to handle it. On shutdown it
/// takes no more, lets in-flight messages finish within the grace period and negatively acknowledges the rest.
/// </summary>
internal sealed partial class SubscriberHost(
    NatsSession nats,
    Topology topology,
    MessageCatalog catalog,
    MessageProcessor processor,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<SubscriberHost> logger
) : BackgroundService
{
    private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(catalog.Subscribers.Select(subscriber => ConsumeAsync(subscriber, stoppingToken)));

        // An acknowledgement is written to the connection and not waited for, and the connection closes right after
        // this. The server answers a ping once it has read what came before it, so none is lost on the way.
        using var limit = new CancellationTokenSource(FlushTimeout, time);
        Task flushed = nats.Connection.PingAsync(limit.Token).AsTask();
        await flushed.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private static async ValueTask<bool> TryEnterAsync(SemaphoreSlim slots, CancellationToken stoppingToken)
    {
        try
        {
            await slots.WaitAsync(stoppingToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The next message, or none after a while. With none, there is room again.</summary>
    private static async Task<INatsJSMsg<byte[]>?> TakeAsync(
        INatsJSConsumer consumer,
        SemaphoreSlim slots,
        CancellationToken stoppingToken
    )
    {
        INatsJSMsg<byte[]>? delivery = null;
        try
        {
            delivery = await consumer.NextAsync<byte[]>(cancellationToken: stoppingToken);
            return delivery;
        }
        finally
        {
            if (delivery is null)
                slots.Release();
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A consumer never stops: unacknowledged messages are redelivered once it is consuming again."
    )]
    [SuppressMessage(
        "Reliability",
        "CA2025:Do not pass 'IDisposable' instances into unawaited tasks",
        Justification = "Every task that holds the semaphore is awaited before this method returns and disposes it."
    )]
    private async Task ConsumeAsync(SubscriberDescriptor subscriber, CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var atOnce = Math.Min(subscriber.AtOnce ?? settings.Concurrency, settings.Concurrency);
        using var slots = new SemaphoreSlim(atOnce);
        using var grace = new CancellationTokenSource();
        ConcurrentDictionary<Task, byte> inFlight = new();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await topology.EnsureAsync(stoppingToken);
                var consumer = await nats.JetStream.GetConsumerAsync(
                    Names.Stream(subscriber.Message.Module),
                    subscriber.Consumer,
                    stoppingToken
                );
                // First the room, and then the message: one that is here and does not begin is given to another after a while,
                // and each time is one of the few it has.
                while (await TryEnterAsync(slots, stoppingToken))
                {
                    if (await TakeAsync(consumer, slots, stoppingToken) is not { } delivery)
                        continue;

                    var task = RunAsync(subscriber, delivery, slots, grace.Token);
                    inFlight[task] = 0;
                    _ = task.ContinueWith(
                        done => inFlight.TryRemove(done, out _),
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default
                    );
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Log.ConsumerFailed(logger, exception, subscriber.Consumer);
                await Task.Delay(settings.PollInterval, time, stoppingToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        grace.CancelAfter(settings.ShutdownGrace);
        await Task.WhenAll(inFlight.Keys).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A delivery that could not be settled is redelivered by the server; the inbox makes that safe."
    )]
    private async Task RunAsync(
        SubscriberDescriptor subscriber,
        INatsJSMsg<byte[]> delivery,
        SemaphoreSlim slots,
        CancellationToken graceToken
    )
    {
        await Task.Yield();
        try
        {
            await processor.ProcessAsync(subscriber, delivery, graceToken);
        }
        catch (OperationCanceledException) when (graceToken.IsCancellationRequested)
        {
            await delivery
                .NakAsync(cancellationToken: CancellationToken.None)
                .AsTask()
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
        catch (Exception exception)
        {
            Log.Unsettled(logger, exception, subscriber.Consumer);
        }
        finally
        {
            slots.Release();
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Error, Message = "The consumer {Consumer} failed; it resumes shortly.")]
        public static partial void ConsumerFailed(ILogger logger, Exception exception, string consumer);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "{Consumer} could not settle a delivery; the server redelivers it."
        )]
        public static partial void Unsettled(ILogger logger, Exception exception, string consumer);
    }
}
