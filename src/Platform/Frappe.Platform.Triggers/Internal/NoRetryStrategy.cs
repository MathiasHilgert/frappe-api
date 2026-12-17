namespace Frappe.Platform.Triggers.Internal;

/// <summary>Runs the trigger once. Replaced by the persistence capability's execution strategy.</summary>
internal sealed class NoRetryStrategy : ITriggerRetryStrategy
{
    public ValueTask<T> ExecuteAsync<T>(
        Func<int, CancellationToken, ValueTask<T>> attempt,
        CancellationToken cancellationToken
    ) => attempt(1, cancellationToken);
}
