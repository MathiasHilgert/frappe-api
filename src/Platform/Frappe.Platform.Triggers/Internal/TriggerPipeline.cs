using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>The trigger pipeline. The steps run in the order declared by <see cref="TriggerPipelineOrder"/>.</summary>
internal sealed class TriggerPipeline(
    IServiceScopeFactory scopes,
    ITriggerRetryStrategy retry,
    IUnitOfWorkFactory unitOfWork,
    IAuditRecorder audit,
    TimeProvider time,
    ILogger<TriggerPipeline> logger
) : ITriggerPipeline
{
    public async ValueTask<TriggerOutcome<T>> RunAsync<T>(
        TriggerInvocation invocation,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(verdict);

        var descriptor = invocation.Descriptor;
        // A message continues the trace of the trigger that sent it: one request is one trace, end to end.
        using var activity = invocation.TraceParent is { } parent
            ? Telemetry.Source.StartActivity(descriptor.Name, ActivityKindOf(descriptor.Kind), parent)
            : Telemetry.Source.StartActivity(descriptor.Name, ActivityKindOf(descriptor.Kind));
        var started = time.GetTimestamp();

        // Reserved once per run: a retried attempt must not find its own reservation and answer as a duplicate.
        var reservation = new Reservation();
        var operationId = Guid.CreateVersion7(time.GetUtcNow());
        activity?.SetTag("frappe.operation.id", operationId.ToString("D"));
        Dictionary<string, object?> done = new(StringComparer.Ordinal);
        try
        {
            var outcome = await retry.ExecuteAsync(
                (attempt, token) =>
                    AttemptAsync(invocation, operationId, reservation, done, body, verdict, attempt, token),
                cancellationToken
            );

            var read = outcome.Value is null ? default : verdict(outcome.Value);
            var errorCode = outcome.Error?.Code ?? read.ErrorCode;
            var isFault = outcome.Error is { } error ? error.Kind == ErrorKind.Unavailable : read.IsFault;
            // A handler that refuses a part of what it could give refuses as the policy does, for whoever watches denials.
            var status =
                outcome.Status == TriggerStatus.Failed && read.IsRefused ? TriggerStatus.Forbidden : outcome.Status;
            activity?.SetTag("frappe.trigger.outcome", status.ToString());
            if (
                outcome.Status
                is not (TriggerStatus.Succeeded or TriggerStatus.AlreadyHandled or TriggerStatus.Duplicate)
            )
                activity?.SetStatus(ActivityStatusCode.Error, errorCode);

            Telemetry.Record(descriptor, status.ToString(), errorCode, isFault, time.GetElapsedTime(started));
            Log.Ended(logger, descriptor.Name, status, errorCode, isFault);
            return outcome;
        }
        catch (OperationCanceledException)
            when (descriptor.Kind == TriggerKind.Endpoint && cancellationToken.IsCancellationRequested)
        {
            // Whoever asked left before the answer. Nothing of ours failed, and no objective pays for it.
            activity?.SetTag("frappe.trigger.outcome", "Cancelled");
            Telemetry.Record(descriptor, "Cancelled", errorCode: null, isFault: false, time.GetElapsedTime(started));
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            Telemetry.Record(descriptor, "Exception", errorCode: null, isFault: true, time.GetElapsedTime(started));
            Log.TriggerFailed(logger, exception, descriptor.Name);
            throw;
        }
    }

    private static ActivityKind ActivityKindOf(TriggerKind kind) =>
        kind switch
        {
            TriggerKind.Endpoint => ActivityKind.Server,
            TriggerKind.Subscriber or TriggerKind.Saga => ActivityKind.Consumer,
            _ => ActivityKind.Internal,
        };

    private static async ValueTask<TriggerOutcome<T>> RunInUnitOfWorkAsync<T>(
        Run<T> run,
        IUnitOfWorkSession session,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        TriggerScope scope,
        CancellationToken cancellationToken
    )
    {
        run.Steps.Add(TriggerStep.Handler);
        var value = await body(scope, cancellationToken);
        var read = verdict(value);
        if (!read.IsSuccess)
        {
            await session.RollbackAsync(cancellationToken);
            return await run.FailAsync(value, error: null, read.ErrorCode, cancellationToken);
        }

        run.Steps.Add(TriggerStep.PublishersAndOutbox);
        var error = await session.FlushAsync(cancellationToken);
        if (error is null && run.Inbox is not null && run.InboxKey is { } key)
        {
            // Two deliveries of one message can both pass the dedupe check; only one of them records it.
            if (!await run.Inbox.RecordAsync(key, cancellationToken))
            {
                await session.RollbackAsync(cancellationToken);
                return run.Stop(TriggerStatus.Duplicate);
            }
        }

        if (error is null)
        {
            run.Steps.Add(TriggerStep.Commit);
            error = await session.CommitAsync(cancellationToken);
        }

        if (error is not null)
        {
            // A named constraint reports at flush or commit what a handler check reports earlier, so a code
            // declared as already handled counts the same wherever it surfaces.
            await session.RollbackAsync(cancellationToken);
            return await run.FailAsync(value, error, cancellationToken);
        }

        run.Steps.Add(TriggerStep.PostCommit);
        await run.State.RunAfterCommitAsync();
        return new(TriggerStatus.Succeeded, value, Error: null, run.Steps);
    }

    /// <summary>
    /// The checks ran in a short read-only transaction. The handler now runs with no ambient unit of work, and
    /// each inner command opens, commits and counts its own through <c>IUnitOfWorkScope</c>.
    /// </summary>
    private static async ValueTask<TriggerOutcome<T>> RunExternalEffectAsync<T>(
        Run<T> run,
        IUnitOfWorkSession session,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        TriggerScope scope,
        CancellationToken cancellationToken
    )
    {
        var error = await session.CommitAsync(cancellationToken);
        if (error is not null)
            return run.Stop(TriggerStatus.Failed, error);

        run.State.InboxKey = run.InboxKey;
        run.Steps.Add(TriggerStep.Handler);
        var value = await body(scope, cancellationToken);
        var read = verdict(value);
        return read.IsSuccess
            ? new(TriggerStatus.Succeeded, value, Error: null, run.Steps)
            : await run.FailAsync(value, error: null, read.ErrorCode, cancellationToken);
    }

    /// <summary>Reserves the key, or says how this request ends because another one has it.</summary>
    private static async ValueTask<TriggerOutcome<T>?> ReserveAsync<T>(
        Run<T> run,
        IdempotencyRequest key,
        CancellationToken cancellationToken
    )
    {
        run.Steps.Add(TriggerStep.IdempotencyReservation);
        var store = run.Services.GetRequiredService<IIdempotencyStore>();
        if (!run.Reservation.IsHeld)
        {
            var reservation = await store.ReserveAsync(key, cancellationToken);
            if (reservation.State != IdempotencyState.Held)
                return run.Stop(TriggerStatus.Duplicate) with { Idempotency = reservation };

            run.Reservation.IsHeld = true;
            return null;
        }

        // A retry after a commit whose outcome was unknown: when the commit landed, nothing runs again.
        return await store.FindCompletedAsync(key, cancellationToken) is { } landed
            ? run.Stop(TriggerStatus.Duplicate) with
            {
                Idempotency = new IdempotencyReservation(IdempotencyState.Completed, landed),
            }
            : null;
    }

    /// <summary>What the audit has to be told of a run, when no unit of work told it.</summary>
    private static AuditNoticeKind? NoticeOf<T>(Run<T> run, TriggerOutcome<T> outcome, Func<T, TriggerVerdict> verdict)
    {
        var descriptor = run.Invocation.Descriptor;
        var read = outcome.Value is null ? default : verdict(outcome.Value);
        switch (outcome.Status)
        {
            // An authorizer that breaks refuses everybody: that is an outage of ours, and nobody tried anything.
            case TriggerStatus.Forbidden:
                return run.IsAuthorizerBroken ? null : AuditNoticeKind.Denied;
            case TriggerStatus.Failed when read.IsRefused:
                return AuditNoticeKind.Denied;
            case TriggerStatus.Succeeded when descriptor.IsDelicateRead && !run.State.IsReadFollowed:
                return AuditNoticeKind.Read;
            case TriggerStatus.Failed when descriptor.IsOfSession || run.State.IsTryToComeIn:
                var isOurs = outcome.Error is { } error ? error.Kind == ErrorKind.Unavailable : read.IsFault;
                return isOurs || read.IsMalformed ? null : AuditNoticeKind.FailedSession;
            default:
                return null;
        }
    }

    private async ValueTask<TriggerOutcome<T>> AttemptAsync<T>(
        TriggerInvocation invocation,
        Guid operationId,
        Reservation reservation,
        Dictionary<string, object?> done,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        int attempt,
        CancellationToken cancellationToken
    )
    {
        List<TriggerStep> steps = [TriggerStep.Telemetry, TriggerStep.ExecutionStrategy];

        // Each attempt runs in a fresh scope: fresh adapters, no domain events left from a failed attempt.
        var scope = scopes.CreateAsyncScope();
        await using (scope)
        {
            var services = scope.ServiceProvider;
            var state = services.GetRequiredService<ExecutionState>();
            state.Enter(invocation, operationId, done);
            var run = new Run<T>(invocation, services, state, services.GetService<IInbox>(), reservation, steps);

            steps.Add(TriggerStep.UnitOfWorkOpen);
            var outcome = await ReservedWorkAsync(run, body, verdict, attempt, cancellationToken);
            return await RecordAsync(run, outcome, verdict, cancellationToken);
        }
    }

    /// <summary>The unit of work of an attempt, behind its idempotency key when it has one.</summary>
    private async ValueTask<TriggerOutcome<T>> ReservedWorkAsync<T>(
        Run<T> run,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        int attempt,
        CancellationToken cancellationToken
    )
    {
        if (run.Invocation.Idempotency is not { } key)
            return await WorkAsync(run, body, verdict, attempt, isExpired: null, cancellationToken);

        var (stopped, isExpired) = await CheckAndReserveAsync(run, key, cancellationToken);
        return stopped ?? await WorkAsync(run, body, verdict, attempt, isExpired, cancellationToken);
    }

    /// <summary>
    /// Writes in the audit what no unit of work left there, once none is open: a trigger that held one connection while it
    /// waited for another could wait for ever. A delicate read that cannot be written is not answered.
    /// </summary>
    private async ValueTask<TriggerOutcome<T>> RecordAsync<T>(
        Run<T> run,
        TriggerOutcome<T> outcome,
        Func<T, TriggerVerdict> verdict,
        CancellationToken cancellationToken
    )
    {
        var descriptor = run.Invocation.Descriptor;
        if (NoticeOf(run, outcome, verdict) is not { } kind)
            return outcome;

        // Whoever was refused may leave without waiting for the answer, and it happened all the same.
        var isRead = kind == AuditNoticeKind.Read;
        var recorded = await audit.RecordAsync(
            run.State.Notice(kind, descriptor),
            isRead ? cancellationToken : CancellationToken.None
        );
        if (recorded || !isRead)
            return outcome;

        Log.ReadNotRecorded(logger, descriptor.Name);
        return run.Stop(TriggerStatus.Failed, PlatformErrors.DependencyUnavailable);
    }

    /// <summary>The unit of work of an attempt.</summary>
    /// <typeparam name="T">What the body returns.</typeparam>
    /// <param name="run">The attempt.</param>
    /// <param name="body">The handler.</param>
    /// <param name="verdict">Reads the outcome of the body.</param>
    /// <param name="attempt">The number of the attempt.</param>
    /// <param name="isExpired">What the checks said of the deadline; <see langword="null"/> when they still have to
    /// run.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    private async ValueTask<TriggerOutcome<T>> WorkAsync<T>(
        Run<T> run,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        int attempt,
        bool? isExpired,
        CancellationToken cancellationToken
    )
    {
        var descriptor = run.Invocation.Descriptor;
        var session = await unitOfWork.BeginAsync(
            run.Services,
            new(run.Invocation.Principal.TenantId, descriptor.IsReadOnly || descriptor.IsExternalEffect),
            cancellationToken
        );
        await using (session)
        {
            if (!descriptor.IsExternalEffect)
                run.State.Attach(session);

            try
            {
                if (isExpired is null)
                {
                    (var denied, isExpired) = await PreflightAsync(run, cancellationToken);
                    if (denied is not null)
                    {
                        await session.RollbackAsync(cancellationToken);
                        return denied;
                    }
                }

                var scope = new TriggerScope(run.Services, isExpired.Value, attempt);
                return descriptor.IsExternalEffect
                    ? await RunExternalEffectAsync(run, session, body, verdict, scope, cancellationToken)
                    : await RunInUnitOfWorkAsync(run, session, body, verdict, scope, cancellationToken);
            }
            finally
            {
                run.State.Detach();
            }
        }
    }

    /// <summary>
    /// The checks in a short read-only unit of work, and then the reservation, with none open. A reservation commits
    /// on a connection of its own: a trigger that held one while it waited for another would, with enough of them at
    /// once, leave every trigger waiting for a connection that only the others can give back.
    /// </summary>
    private async ValueTask<(TriggerOutcome<T>? Stopped, bool IsExpired)> CheckAndReserveAsync<T>(
        Run<T> run,
        IdempotencyRequest key,
        CancellationToken cancellationToken
    )
    {
        bool isExpired;
        var checks = await unitOfWork.BeginAsync(
            run.Services,
            new(run.Invocation.Principal.TenantId, ReadOnly: true),
            cancellationToken
        );
        await using (checks)
        {
            (var denied, isExpired) = await PreflightAsync(run, cancellationToken);
            // Nothing was written, and nothing read here is kept: the handler reads in its own unit of work.
            await checks.RollbackAsync(cancellationToken);
            if (denied is not null)
                return (denied, false);
        }

        return (await ReserveAsync(run, key, cancellationToken), isExpired);
    }

    /// <summary>
    /// The language of the run, authorization, required dependencies, inbox dedupe and the deadline check.
    /// </summary>
    private async ValueTask<(TriggerOutcome<T>? Denied, bool IsExpired)> PreflightAsync<T>(
        Run<T> run,
        CancellationToken cancellationToken
    )
    {
        var descriptor = run.Invocation.Descriptor;
        run.State.Speak(
            run.Invocation.Locale
                ?? await run
                    .Services.GetRequiredService<LocaleResolver>()
                    .DefaultOfAsync(run.Invocation.Principal.TenantId, cancellationToken)
        );

        run.Steps.Add(TriggerStep.Authorization);
        var denial = await AuthorizeAsync(run, cancellationToken);
        if (denial is { } status)
            return (run.Stop(status), false);

        run.Steps.Add(TriggerStep.RequiredDependencies);
        var health = run.Services.GetRequiredService<IDependencyHealth>();
        var unavailable = descriptor.RequiredDependencies.FirstOrDefault(port => !health.IsAvailable(port));
        if (unavailable is not null)
        {
            Log.DependencyUnavailable(logger, descriptor.Name, unavailable.Name);
            return (run.Stop(TriggerStatus.Failed, PlatformErrors.DependencyUnavailable), false);
        }

        if (run.Inbox is not null && run.InboxKey is { } key)
        {
            run.Steps.Add(TriggerStep.InboxDedupe);
            if (await run.Inbox.IsProcessedAsync(key, cancellationToken))
                return (run.Stop(TriggerStatus.Duplicate), false);
        }

        // After the dedupe, so an old message whose effect is already recorded is still acknowledged.
        if (
            descriptor.KeyRetention is { } retention
            && run.Invocation.SentAt is { } sentAt
            && time.GetUtcNow() - sentAt > retention
        )
        {
            Log.KeyRetentionExceeded(logger, descriptor.Name, run.Invocation.MessageId, sentAt);
            return (run.Stop(TriggerStatus.Failed, PlatformErrors.KeyRetentionExceeded), false);
        }

        var isExpired = false;
        if (run.Invocation.ExpiresAt is { } expiresAt)
        {
            run.Steps.Add(TriggerStep.DeadlineCheck);
            isExpired = time.GetUtcNow() >= expiresAt;
        }

        return (null, isExpired);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Authorization fails closed on any error; the exception is logged."
    )]
    private async ValueTask<TriggerStatus?> AuthorizeAsync<T>(Run<T> run, CancellationToken cancellationToken)
    {
        var descriptor = run.Invocation.Descriptor;
        var principal = run.Invocation.Principal;
        if (descriptor.Policy is not { } policy)
            return TriggerStatus.Forbidden;

        // The system principal satisfies every policy, but an HTTP request never runs as the system principal.
        if (principal.Kind == PrincipalKind.System)
            return descriptor.Kind == TriggerKind.Endpoint ? TriggerStatus.Forbidden : null;

        if (policy is SystemAttribute)
            return TriggerStatus.Forbidden;

        if (principal.Kind == PrincipalKind.Anonymous && policy is not (PublicAttribute or WebhookAttribute))
            return TriggerStatus.Unauthenticated;

        // What is one's own is found by the id of an account, which is a UUID. A made-up session of development may
        // hold a name instead: it is nobody's.
        if (policy is SelfAttribute && !Guid.TryParse(principal.SubjectId, out _))
            return TriggerStatus.Unauthenticated;

        try
        {
            // What is one's own needs no permission, so nobody is asked.
            var allowed =
                policy is SelfAttribute
                || await run
                    .Services.GetRequiredService<IAuthorizer>()
                    .IsAllowedAsync(new(principal, policy, descriptor.Message), cancellationToken);
            if (!allowed)
                return TriggerStatus.Forbidden;

            // Asked last: whoever may not do it is not sent to prove who they are for nothing.
            return descriptor.RequiresStepUp && !IsProven(principal) ? TriggerStatus.ReauthenticationRequired : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.AuthorizerFailed(logger, exception, descriptor.Name);
            run.IsAuthorizerBroken = true;
            return TriggerStatus.Forbidden;
        }
    }

    /// <summary>
    /// Another replica's clock may run a little ahead, so a proof of the near future counts, and no other.
    /// </summary>
    private bool IsProven(ICurrentPrincipal principal) =>
        principal.ProvenAt is { } provenAt && (time.GetUtcNow() - provenAt).Duration() < StepUpAttribute.Window;

    /// <summary>The idempotency reservation of one run, shared by its attempts.</summary>
    private sealed class Reservation
    {
        public bool IsHeld { get; set; }
    }

    /// <summary>The moving parts of one attempt.</summary>
    private sealed record Run<T>(
        TriggerInvocation Invocation,
        IServiceProvider Services,
        ExecutionState State,
        IInbox? Inbox,
        Reservation Reservation,
        List<TriggerStep> Steps
    )
    {
        public InboxKey? InboxKey { get; } =
            Invocation is { Descriptor.Consumer: { } consumer, MessageId: { } messageId }
                ? new InboxKey(Invocation.Descriptor.Module ?? string.Empty, consumer, messageId)
                : null;

        /// <summary>Whether it was refused because nobody could say whether it is allowed.</summary>
        public bool IsAuthorizerBroken { get; set; }

        public TriggerOutcome<T> Stop(TriggerStatus status, Error? error = null) => new(status, default, error, Steps);

        /// <summary>
        /// A failed body rolled everything back. A code declared as already handled still records the inbox row,
        /// in its own short transaction, and counts as success.
        /// </summary>
        public ValueTask<TriggerOutcome<T>> FailAsync(T value, Error error, CancellationToken cancellationToken) =>
            FailAsync(value, error, error.Code, cancellationToken);

        public async ValueTask<TriggerOutcome<T>> FailAsync(
            T value,
            Error? error,
            string? errorCode,
            CancellationToken cancellationToken
        )
        {
            var alreadyHandled = errorCode is not null && Invocation.Descriptor.AlreadyHandledCodes.Contains(errorCode);
            if (!alreadyHandled)
                return new(TriggerStatus.Failed, value, error, Steps);

            if (Inbox is not null && InboxKey is { } key)
                await Inbox.RecordSeparatelyAsync(key, cancellationToken);

            return new(TriggerStatus.AlreadyHandled, value, Error: null, Steps);
        }
    }
}
