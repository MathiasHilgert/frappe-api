using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Sends again the scheduled messages that were lost, as when the database was down for longer than they are retried.
/// A saga or an aggregate that waits for one would wait forever: nothing else looks at it.
/// </summary>
[Schedule("0 3/10 * * * ?"), Global]
internal sealed partial class ResendLostMessagesJob(
    MessageCatalog catalog,
    LostMessages lost,
    ILogger<ResendLostMessagesJob> logger
) : IJob
{
    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Only a module-private message is scheduled, and its own module handles it.
        var handlers = catalog
            .Subscribers.Where(subscriber => subscriber.Message.Kind == MessageKind.Internal)
            .ToLookup(subscriber => subscriber.Module, StringComparer.Ordinal);
        foreach (var module in catalog.Modules.Where(handlers.Contains))
        {
            var sent = await lost.SendAgainAsync(module, [.. handlers[module]], context.ScheduledAt, cancellationToken);
            if (sent > 0)
                Log.SentAgain(logger, sent, module);
        }

        return Result.Success;
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "{Count} scheduled messages of {Module} were due and never handled; they are sent again."
        )]
        public static partial void SentAgain(ILogger logger, int count, string module);
    }
}
