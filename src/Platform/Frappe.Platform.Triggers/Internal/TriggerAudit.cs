using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>Tells the audit of a run that no unit of work told it of: refusals, delicate reads and failed sessions.</summary>
internal sealed class TriggerAudit(IAuditRecorder recorder, ILogger<TriggerPipeline> logger)
{
    /// <summary>Tells how the run ended. A delicate read that cannot be written is not answered.</summary>
    public async ValueTask<TriggerStop?> TellAsync(
        TriggerAttempt attempt,
        TriggerStatus status,
        TriggerVerdict read,
        CancellationToken cancellationToken
    )
    {
        if (NoticeOf(attempt, status, read) is not { } kind)
            return null;

        // Whoever was refused may leave without waiting for the answer, and it happened all the same.
        var isRead = kind == AuditNoticeKind.Read;
        var isRecorded = await recorder.RecordAsync(
            attempt.State.Notice(kind, attempt.Descriptor),
            isRead ? cancellationToken : CancellationToken.None
        );
        if (isRecorded || !isRead)
            return null;

        Log.ReadNotRecorded(logger, attempt.Descriptor.Name);
        return new(TriggerStatus.Failed, PlatformErrors.DependencyUnavailable);
    }

    private static AuditNoticeKind? NoticeOf(TriggerAttempt attempt, TriggerStatus status, TriggerVerdict read)
    {
        var descriptor = attempt.Descriptor;
        var isTryToComeIn = descriptor.IsOfSession || attempt.State.IsTryToComeIn;
        return status switch
        {
            // An authorizer that breaks refuses everybody: that is an outage of ours, and nobody tried anything.
            TriggerStatus.Forbidden when !attempt.IsAuthorizerBroken => AuditNoticeKind.Denied,
            TriggerStatus.Failed when read.IsRefused => AuditNoticeKind.Denied,
            TriggerStatus.Succeeded when descriptor.IsDelicateRead && !attempt.State.IsReadFollowed =>
                AuditNoticeKind.Read,
            // An outage of ours is no try to come in, and neither is a request that makes no sense.
            TriggerStatus.Failed when isTryToComeIn && !read.IsFault && !read.IsMalformed =>
                AuditNoticeKind.FailedSession,
            _ => null,
        };
    }
}
