using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>Measures, every few seconds, how long messages have been waiting in each outbox and dead-letter stream.</summary>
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
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A measure that cannot be taken now is taken on the next tick; the alerts on the dependency itself say why."
    )]
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.BacklogInterval, time);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await topology.EnsureAsync(stoppingToken);
                foreach (var module in catalog.Modules)
                    await MeasureAsync(module, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.NotMeasured(logger, exception);
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task MeasureAsync(string module, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var waiting = await outbox.OldestWaitingAsync(module, cancellationToken);
        BacklogTelemetry.RecordOutbox(module, waiting is { } since ? now - since : TimeSpan.Zero);

        var stream = await nats.JetStream.GetStreamAsync(
            Names.DeadLetterStream(module),
            cancellationToken: cancellationToken
        );
        var state = stream.Info.State;
        var oldest =
            state.Messages > 0 && state.FirstTs is { } first
                ? now - DateTimeOffset.Parse(first, CultureInfo.InvariantCulture)
                : TimeSpan.Zero;
        BacklogTelemetry.RecordDeadLetters(module, state.Messages, oldest);
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Warning, Message = "The messaging backlog could not be measured.")]
        public static partial void NotMeasured(ILogger logger, Exception exception);
    }
}
