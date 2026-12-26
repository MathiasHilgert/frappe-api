using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>One span, one measure and at most one log line of how each run ended, retries included.</summary>
internal sealed class TriggerTelemetry(TimeProvider time, ILogger<TriggerPipeline> logger)
{
    /// <summary>The outcome of a run that whoever asked for it did not wait for.</summary>
    private const string Cancelled = "Cancelled";

    /// <summary>The outcome of a run that ended in an exception.</summary>
    private const string Thrown = "Exception";

    public async ValueTask<TriggerOutcome<T>> ObserveAsync<T>(
        TriggerRun run,
        TriggerWork<T> work,
        Func<CancellationToken, ValueTask<TriggerOutcome<T>>> execute,
        CancellationToken cancellationToken
    )
    {
        var descriptor = run.Descriptor;
        using var activity = Start(run);
        var started = time.GetTimestamp();
        try
        {
            var outcome = await execute(cancellationToken);
            Ended(activity, descriptor, outcome.Status, work.Read(outcome), time.GetElapsedTime(started));
            return outcome;
        }
        catch (OperationCanceledException)
            when (descriptor.Kind == TriggerKind.Endpoint && cancellationToken.IsCancellationRequested)
        {
            // Whoever asked left before the answer. Nothing of ours failed, and no objective pays for it.
            activity?.SetTag("frappe.trigger.outcome", Cancelled);
            Telemetry.Record(descriptor, Cancelled, errorCode: null, isFault: false, time.GetElapsedTime(started));
            throw;
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            Telemetry.Record(descriptor, Thrown, errorCode: null, isFault: true, time.GetElapsedTime(started));
            Log.TriggerFailed(logger, exception, descriptor.Name);
            throw;
        }
    }

    /// <summary>A message continues the trace of the trigger that sent it: one request is one trace, end to end.</summary>
    private static Activity? Start(TriggerRun run)
    {
        var kind = ActivityKindOf(run.Descriptor.Kind);
        var activity = run.Invocation.TraceParent is { } parent
            ? Telemetry.Source.StartActivity(run.Descriptor.Name, kind, parent)
            : Telemetry.Source.StartActivity(run.Descriptor.Name, kind);
        return activity?.SetTag("frappe.operation.id", run.OperationId.ToString("D"));
    }

    private static ActivityKind ActivityKindOf(TriggerKind kind) =>
        kind switch
        {
            TriggerKind.Endpoint => ActivityKind.Server,
            TriggerKind.Subscriber or TriggerKind.Saga => ActivityKind.Consumer,
            _ => ActivityKind.Internal,
        };

    private void Ended(
        Activity? activity,
        TriggerDescriptor descriptor,
        TriggerStatus status,
        TriggerVerdict read,
        TimeSpan elapsed
    )
    {
        // A handler that refuses a part of what it could give refuses as the policy does, for whoever watches denials.
        var shown = status == TriggerStatus.Failed && read.IsRefused ? TriggerStatus.Forbidden : status;
        activity?.SetTag("frappe.trigger.outcome", shown.ToString());
        if (status is not (TriggerStatus.Succeeded or TriggerStatus.AlreadyHandled or TriggerStatus.Duplicate))
            activity?.SetStatus(ActivityStatusCode.Error, read.ErrorCode);

        Telemetry.Record(descriptor, shown.ToString(), read.ErrorCode, read.IsFault, elapsed);
        Log.Ended(logger, descriptor.Name, shown, read.ErrorCode, read.IsFault);
    }
}
