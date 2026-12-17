using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

internal sealed class RetryTransientFailures : ITriggerRetryStrategy
{
    private const int MaxAttempts = 3;

    public async ValueTask<T> ExecuteAsync<T>(
        Func<int, CancellationToken, ValueTask<T>> attempt,
        CancellationToken cancellationToken
    )
    {
        for (var number = 1; ; number++)
        {
            try
            {
                return await attempt(number, cancellationToken);
            }
            catch (TransientFailureException) when (number < MaxAttempts)
            {
                // Retried: the next attempt starts from scratch.
            }
        }
    }
}
