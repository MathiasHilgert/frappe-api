using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>
/// The trigger pipeline, from the outside in: telemetry, retries, a scope per attempt, the unit of work, the checks and
/// the handler, in the order declared by <see cref="TriggerPipelineOrder"/>. With an idempotency key, the checks run in a
/// unit of work of their own, and the key is reserved before the one of the handler opens.
/// <para>
/// This class owns the order and which connections are open; what each step does is in a class of its own. The order
/// is written out and not registered, because it is one and nobody adds to it from outside. Every step logs under this
/// class, which is the category an operator filters by.
/// </para>
/// </summary>
internal sealed class TriggerPipeline(
    TriggerTelemetry telemetry,
    ITriggerRetryStrategy retry,
    IServiceScopeFactory scopes,
    TriggerChecks checks,
    IUnitOfWorkFactory unitOfWork,
    TriggerAudit audit,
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

        TriggerRun run = new(invocation, Guid.CreateVersion7(time.GetUtcNow()));
        TriggerWork<T> work = new(body, verdict);
        return await telemetry.ObserveAsync(
            run,
            work,
            () => AttemptAsync(run, work, cancellationToken),
            cancellationToken
        );
    }

    private async ValueTask<TriggerOutcome<T>> AttemptAsync<T>(
        TriggerRun run,
        TriggerWork<T> work,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await retry.ExecuteAsync(
                (number, token) => AttemptAsync(run, work, number, token),
                cancellationToken
            );
        }
        catch (WaitedTooLongException exception)
        {
            // The unit of work that waited was rolled back on the way here.
            Log.WaitedTooLong(logger, exception, run.Descriptor.Name);
            return new(TriggerStatus.Failed, default, PlatformErrors.WaitedTooLong, []);
        }
    }

    /// <summary>Each attempt runs in a fresh scope: fresh adapters, no domain events left from a failed attempt.</summary>
    private async ValueTask<TriggerOutcome<T>> AttemptAsync<T>(
        TriggerRun run,
        TriggerWork<T> work,
        int number,
        CancellationToken cancellationToken
    )
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope)
        {
            var state = scope.ServiceProvider.GetRequiredService<ExecutionState>();
            state.Enter(run.Invocation, run.OperationId, run.Done);
            TriggerAttempt attempt = new(run, number, scope.ServiceProvider, state);

            var outcome = run.Invocation.Idempotency is { } key
                ? await RunBehindKeyAsync(attempt, work, key, cancellationToken)
                : await CheckAndExecuteAsync(attempt, work, isChecked: false, cancellationToken);

            // Told once no unit of work is open: a trigger that held one connection while it waited for another could
            // wait for ever.
            var stop = await audit.TellAsync(attempt, outcome.Status, work.Read(outcome), cancellationToken);
            return stop?.Outcome<T>(attempt) ?? outcome;
        }
    }

    /// <summary>
    /// The checks in a short read-only unit of work, and then the reservation, with none open. A reservation commits
    /// on a connection of its own: a trigger that held one while it waited for another would, with enough of them at
    /// once, leave every trigger waiting for a connection that only the others can give back.
    /// </summary>
    private async ValueTask<TriggerOutcome<T>> RunBehindKeyAsync<T>(
        TriggerAttempt attempt,
        TriggerWork<T> work,
        IdempotencyRequest key,
        CancellationToken cancellationToken
    )
    {
        var stop = await CheckApartAsync(attempt, cancellationToken)
            ?? await TriggerIdempotency.ReserveAsync(attempt, key, cancellationToken);
        return stop?.Outcome<T>(attempt)
            ?? await CheckAndExecuteAsync(attempt, work, isChecked: true, cancellationToken);
    }

    private async ValueTask<TriggerStop?> CheckApartAsync(TriggerAttempt attempt, CancellationToken cancellationToken)
    {
        var session = await BeginAsync(attempt, isReadOnly: true, cancellationToken);
        await using (session)
        {
            var stop = await checks.RunAsync(attempt, cancellationToken);
            // Nothing was written, and nothing read here is kept: the handler reads in its own unit of work.
            await session.RollbackAsync(CancellationToken.None);
            return stop;
        }
    }

    /// <summary>
    /// The unit of work of an attempt: the checks, unless they already ran, and the handler. The handler of an external
    /// effect runs once this unit of work is over.
    /// </summary>
    private async ValueTask<TriggerOutcome<T>> CheckAndExecuteAsync<T>(
        TriggerAttempt attempt,
        TriggerWork<T> work,
        bool isChecked,
        CancellationToken cancellationToken
    )
    {
        var isExternalEffect = attempt.Descriptor.IsExternalEffect;
        var session = await BeginAsync(
            attempt,
            isReadOnly: attempt.Descriptor.IsReadOnly || isExternalEffect,
            cancellationToken
        );
        await using (session)
        {
            if (!isExternalEffect)
                attempt.State.Attach(session);

            try
            {
                if (!isChecked && await checks.RunAsync(attempt, cancellationToken) is { } stop)
                {
                    await session.RollbackAsync(CancellationToken.None);
                    return stop.Outcome<T>(attempt);
                }

                return isExternalEffect
                    ? await TriggerExecution.RunExternalEffectAsync(attempt, work, session, cancellationToken)
                    : await TriggerExecution.RunAndCommitAsync(attempt, work, session, cancellationToken);
            }
            finally
            {
                attempt.State.Detach();
            }
        }
    }

    private ValueTask<IUnitOfWorkSession> BeginAsync(
        TriggerAttempt attempt,
        bool isReadOnly,
        CancellationToken cancellationToken
    ) =>
        unitOfWork.BeginAsync(
            attempt.Services,
            new(attempt.Invocation.Principal.TenantId, isReadOnly),
            cancellationToken
        );
}
