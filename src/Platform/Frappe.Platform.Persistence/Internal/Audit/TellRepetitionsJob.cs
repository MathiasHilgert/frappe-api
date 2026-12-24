using System.Runtime.CompilerServices;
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
    /// <summary>
    /// How many are held in memory. One run goes through all there are: the ones that cannot be told stay the oldest for two
    /// days, and those after them would wait as long.
    /// </summary>
    private const int MostAtOnce = 1000;

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var untold = 0;
        var now = time.GetUtcNow();
        await foreach (var tally in DueAsync(now, cancellationToken))
        {
            try
            {
                var read = await repetitions.ReadAsync(tally, cancellationToken);
                var isLate = now - tally.DueAt >= AuditRepetitions.Kept;
                // Valkey does not answer. It may still have the counts, so they wait for it, and no longer than it keeps them.
                if (read is null && !isLate)
                    return PersistenceErrors.RepetitionsUntold;

                // Nobody knows how many there were any more, and an entry that says it is of days ago is taken for forged.
                if (read is not { } told || (told.IsLost && isLate))
                {
                    await GiveUpAsync(tally, cancellationToken);
                    untold++;
                    continue;
                }

                // Its count stays for whoever tells it: the next run, when its note was changed in between.
                if (!await store.TellAsync(tally, told.Entry, cancellationToken))
                    continue;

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

                await GiveUpAsync(tally, cancellationToken);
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

    private async Task GiveUpAsync(AuditTally tally, CancellationToken cancellationToken)
    {
        await tallies.DropAsync(tally.Id, cancellationToken);
        AuditTelemetry.Lost(tally.Kind);
        Log.GivenUp(logger, tally.Kind);
    }

    private async IAsyncEnumerable<AuditTally> DueAsync(
        DateTimeOffset now,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        IReadOnlyList<AuditTally> due = [];
        do
        {
            due = await tallies.ListDueAsync(now, due is [.., var last] ? last : null, MostAtOnce, cancellationToken);
            foreach (var tally in due)
                yield return tally;
        } while (due.Count == MostAtOnce);
    }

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
