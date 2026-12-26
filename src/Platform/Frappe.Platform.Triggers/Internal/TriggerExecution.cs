using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>The two ways a handler runs: inside the unit of work of its trigger, or outside any.</summary>
internal static class TriggerExecution
{
    /// <summary>Runs the handler, and commits its changes, its messages and its inbox row at once, or none of them.</summary>
    public static async ValueTask<TriggerOutcome<T>> RunAndCommitAsync<T>(
        TriggerAttempt attempt,
        TriggerWork<T> work,
        IUnitOfWorkSession session,
        CancellationToken cancellationToken
    )
    {
        var (value, read) = await work.RunAsync(attempt, cancellationToken);
        if (!read.IsSuccess)
        {
            await session.RollbackAsync(CancellationToken.None);
            return await FailAsync(attempt, value, error: null, read.ErrorCode, cancellationToken);
        }

        attempt.Steps.Add(TriggerStep.PublishersAndOutbox);
        var error = await session.FlushAsync(cancellationToken);
        if (error is null && !await RecordInInboxAsync(attempt, cancellationToken))
        {
            await session.RollbackAsync(CancellationToken.None);
            return new TriggerStop(TriggerStatus.Duplicate).Outcome<T>(attempt);
        }

        if (error is null)
        {
            attempt.Steps.Add(TriggerStep.Commit);
            error = await session.CommitAsync(cancellationToken);
        }

        if (error is not null)
        {
            // A named constraint reports at flush or commit what a handler check reports earlier, so a code
            // declared as already handled counts the same wherever it surfaces.
            await session.RollbackAsync(CancellationToken.None);
            return await FailAsync(attempt, value, error, error.Code, cancellationToken);
        }

        attempt.Steps.Add(TriggerStep.PostCommit);
        await attempt.State.RunAfterCommitAsync();
        return new(TriggerStatus.Succeeded, value, Error: null, attempt.Steps);
    }

    /// <summary>
    /// The checks ran in a short read-only transaction. The handler now runs with no ambient unit of work, and
    /// each inner command opens, commits and counts its own through <c>IUnitOfWorkScope</c>.
    /// </summary>
    public static async ValueTask<TriggerOutcome<T>> RunExternalEffectAsync<T>(
        TriggerAttempt attempt,
        TriggerWork<T> work,
        IUnitOfWorkSession session,
        CancellationToken cancellationToken
    )
    {
        if (await session.CommitAsync(cancellationToken) is { } error)
            return new TriggerStop(TriggerStatus.Failed, error).Outcome<T>(attempt);

        attempt.State.InboxKey = attempt.InboxKey;
        var (value, read) = await work.RunAsync(attempt, cancellationToken);
        return read.IsSuccess
            ? new(TriggerStatus.Succeeded, value, Error: null, attempt.Steps)
            : await FailAsync(attempt, value, error: null, read.ErrorCode, cancellationToken);
    }

    /// <summary>
    /// Two deliveries of one message can both pass the dedupe check; only one of them records it. Gives
    /// <see langword="false"/> to the other.
    /// </summary>
    private static async ValueTask<bool> RecordInInboxAsync(
        TriggerAttempt attempt,
        CancellationToken cancellationToken
    ) => attempt is not { Inbox: { } inbox, InboxKey: { } key } || await inbox.RecordAsync(key, cancellationToken);

    /// <summary>
    /// No unit of work is open any more. A code declared as already handled still records the inbox row,
    /// in its own short transaction, and counts as success.
    /// </summary>
    private static async ValueTask<TriggerOutcome<T>> FailAsync<T>(
        TriggerAttempt attempt,
        T value,
        Error? error,
        string? errorCode,
        CancellationToken cancellationToken
    )
    {
        if (errorCode is null || !attempt.Descriptor.AlreadyHandledCodes.Contains(errorCode))
            return new(TriggerStatus.Failed, value, error, attempt.Steps);

        if (attempt is { Inbox: { } inbox, InboxKey: { } key })
            await inbox.RecordSeparatelyAsync(key, cancellationToken);

        return new(TriggerStatus.AlreadyHandled, value, Error: null, attempt.Steps);
    }
}
