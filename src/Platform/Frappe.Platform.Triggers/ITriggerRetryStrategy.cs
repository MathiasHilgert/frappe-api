namespace Frappe.Platform.Triggers;

/// <summary>
/// The only retry layer for database work. A retry re-runs the trigger from the start; the pipeline gives each
/// attempt a fresh dependency injection scope. The persistence capability provides the real strategy.
/// </summary>
public interface ITriggerRetryStrategy
{
    ValueTask<T> ExecuteAsync<T>(
        Func<int, CancellationToken, ValueTask<T>> attempt,
        CancellationToken cancellationToken
    );
}
