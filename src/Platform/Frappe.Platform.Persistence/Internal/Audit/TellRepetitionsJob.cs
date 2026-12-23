using System.Security.Cryptography;
using System.Text.Json;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Writes one entry for what repeated in a window that is over. One that cannot be written stops no other: it waits for the
/// next run, and is given up when its count is gone too.
/// </summary>
[Schedule("10 * * * * ?"), Global]
internal sealed partial class TellRepetitionsJob(
    IAuditTallies tallies,
    AuditRepetitions repetitions,
    AuditStore store,
    TimeProvider time,
    ILogger<TellRepetitionsJob> logger
) : IJob
{
    /// <summary>What is left waits for the next minute.</summary>
    private const int MostPerRun = 1000;

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var untold = 0;
        var now = time.GetUtcNow();
        foreach (var tally in await tallies.ListDueAsync(now, MostPerRun, cancellationToken))
        {
            try
            {
                // Valkey does not answer. It may still have the counts, so they wait for it.
                if (await repetitions.ReadAsync(tally, cancellationToken) is not { } told)
                    return PersistenceErrors.RepetitionsUntold;

                await store.TellAsync(tally, told.Entry, cancellationToken);
                if (told.IsLost)
                {
                    AuditTelemetry.Lost(tally.Kind);
                    Log.Lost(logger, tally.Kind);
                }
            }
            catch (Exception exception) when (IsOfThisOne(exception))
            {
                Log.Untold(logger, exception, tally.Kind);
                untold++;
                if (now - tally.DueAt < AuditRepetitions.Kept)
                    continue;

                await tallies.DropAsync(tally.Id, cancellationToken);
                AuditTelemetry.Lost(tally.Kind);
                Log.GivenUp(logger, tally.Kind);
            }

            await repetitions.ForgetAsync(tally, cancellationToken);
        }

        // The rest was told. The failure raises the alert of jobs.
        return untold == 0 ? Result.Success : PersistenceErrors.RepetitionsUntold;
    }

    /// <summary>
    /// Whether it says something of one tally and nothing of the rest: a value PostgreSQL does not take, or a key this host
    /// does not have yet.
    /// </summary>
    private static bool IsOfThisOne(Exception exception) =>
        exception
            is PostgresException { IsTransient: false }
                or CryptographicException
                or FormatException
                or JsonException;

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The audit could not tell how many times an entry of {Kind} was repeated."
        )]
        public static partial void Untold(ILogger logger, Exception exception, string kind);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "How many times an entry of {Kind} was repeated is given up: nobody could tell it in time."
        )]
        public static partial void GivenUp(ILogger logger, string kind);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "How many times an entry of {Kind} was repeated was lost: the audit says at least one."
        )]
        public static partial void Lost(ILogger logger, string kind);
    }
}
