namespace Frappe.Platform.Triggers;

/// <summary>
/// Runs a trigger as exactly one unit of work: opened, authorized and committed by the platform.
/// Only the four triggers call it.
/// </summary>
public interface ITriggerPipeline
{
    /// <summary>Runs the trigger body inside the pipeline.</summary>
    /// <typeparam name="T">The type the body returns.</typeparam>
    /// <param name="invocation">The trigger and who it runs as.</param>
    /// <param name="body">Dispatches the handler, resolving it from the attempt's scope.</param>
    /// <param name="verdict">Reads the body's value: commit or roll back.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    ValueTask<TriggerOutcome<T>> RunAsync<T>(
        TriggerInvocation invocation,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        CancellationToken cancellationToken
    );
}
