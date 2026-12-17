using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Moves stored webhooks into the outbox of their module. From there they are ordinary messages: a subscriber
/// does the work in the webhook's tenant, with the same retries, deduplication and dead letters as any other.
/// </summary>
internal sealed partial class WebhookRelay(
    MessageCatalog catalog,
    IWebhookStore webhooks,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<WebhookRelay> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(catalog.Modules.Select(module => RelayAsync(module, stoppingToken)));
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A relay never stops: whatever failed, the webhooks are still in the inbox and the next poll takes them."
    )]
    private async Task RelayAsync(string module, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        while (!cancellationToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                claimed = await webhooks.RelayAsync(module, settings.BatchSize, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.RelayFailed(logger, exception, module);
            }

            if (claimed < settings.BatchSize)
                await Task.Delay(settings.PollInterval, time, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The webhook relay of {Module} failed; it retries on the next poll."
        )]
        public static partial void RelayFailed(ILogger logger, Exception exception, string module);
    }
}
