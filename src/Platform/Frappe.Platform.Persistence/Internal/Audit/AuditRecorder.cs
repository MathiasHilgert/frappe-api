using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Persistence.Internal.Audit;

internal sealed partial class AuditRecorder(
    AuditWriter writer,
    AuditStore store,
    AuditRepetitions repetitions,
    TimeProvider time,
    ILogger<AuditRecorder> logger
) : IAuditRecorder
{
    /// <summary>How long an answer waits for its entry. Whoever was refused is not kept waiting for a database that hangs.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a failure to come in takes to be recorded, whatever is done with it. One is written and another is only
    /// counted, and which of the two depends on whether there is an account: the time of the answer would tell.
    /// </summary>
    private static readonly TimeSpan Evenly = TimeSpan.FromMilliseconds(50);

    public async ValueTask<bool> RecordAsync(AuditNotice notice, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (notice.Kind != AuditNoticeKind.FailedSession)
            return await WriteAsync(notice, cancellationToken);

        var even = Task.Delay(Evenly, time, cancellationToken);
        var recorded = await WriteAsync(notice, cancellationToken);
        await even;
        return recorded;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Whatever stops the entry, the answer is the same: a read is not given and a refusal stands. The exception is logged."
    )]
    private async ValueTask<bool> WriteAsync(AuditNotice notice, CancellationToken cancellationToken)
    {
        var isRead = notice.Kind == AuditNoticeKind.Read;
        using var limit = new CancellationTokenSource(Patience, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        var entry = writer.Compose(notice);
        try
        {
            if (isRead || !await repetitions.CountAsync(entry, either.Token))
                await store.AddAsync(entry, either.Token);

            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Log.NotWritten(logger, exception, entry.Kind, entry.Action);
            // A read that is not recorded is not answered: nothing happened that the audit does not know.
            if (!isRead)
                AuditTelemetry.Lost(entry.Kind);

            return false;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Error, Message = "The audit could not write an entry of {Kind} for {Action}.")]
        public static partial void NotWritten(ILogger logger, Exception exception, string kind, string action);
    }
}
