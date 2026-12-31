using System.Security.Cryptography;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// The only retry layer for database work. It re-runs the whole trigger on a failure PostgreSQL or the network
/// reports as transient (a lost connection, a serialization failure, a deadlock), with exponential backoff. One that
/// PostgreSQL stopped because it took too long is not run again: it would wait as long once more.
/// </summary>
internal sealed class PostgresRetryStrategy(IOptions<PersistenceOptions> options, TimeProvider time)
    : ITriggerRetryStrategy
{
    private const int JitterSteps = 1000;

    /// <summary>Whether the same work may go well if it is run again.</summary>
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is NpgsqlException { IsTransient: true } or TimeoutException)
                return true;
        }

        return false;
    }

    public async ValueTask<T> ExecuteAsync<T>(
        Func<int, CancellationToken, ValueTask<T>> attempt,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var settings = options.Value;
        for (var number = 1; ; number++)
        {
            try
            {
                return await attempt(number, cancellationToken);
            }
            catch (Exception exception) when (WasStopped(exception))
            {
                throw new WaitedTooLongException(exception);
            }
            catch (Exception exception) when (number < settings.MaxAttempts && IsTransient(exception))
            {
                var delay =
                    settings.RetryBaseDelay
                    * Math.Pow(2, number - 1)
                    * (1 + (RandomNumberGenerator.GetInt32(JitterSteps) / (double)JitterSteps));
                await Task.Delay(delay, time, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Whether a statement took all the time that it may. PostgreSQL says the same of one that somebody cancelled, and
    /// that one comes inside of a cancellation.
    /// </summary>
    private static bool WasStopped(Exception exception)
    {
        for (
            var current = exception;
            current is not (null or OperationCanceledException);
            current = current.InnerException
        )
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.QueryCanceled })
                return true;
        }

        return false;
    }
}
