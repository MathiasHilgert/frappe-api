using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Auditing;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

internal sealed partial class PostgresAuditPeriods(AuditorConnections connections, ILogger<PostgresAuditPeriods> logger)
    : IAuditPeriods
{
    private const string List = """
        SELECT period.relname
        FROM pg_inherits AS link
        JOIN pg_class AS period ON period.oid = link.inhrelid
        JOIN pg_class AS branch ON branch.oid = link.inhparent
        WHERE branch.relnamespace = 'platform'::regnamespace
          AND branch.relname IN ('audit_entries_activity', 'audit_entries_access', 'audit_origins_address', 'audit_origins_device')
          AND period.relname ~ '_[0-9]+$'
        """;

    // A table that goes while it is measured has no size.
    private const string Size = """
        SELECT coalesce(sum(pg_total_relation_size(tree.relid)), 0)::bigint
        FROM unnest($1::text[]) AS branch, pg_partition_tree(('platform.' || branch)::regclass) AS tree
        """;

    public async Task<bool> PrepareAsync(int months, CancellationToken cancellationToken)
    {
        var added = await RunAsync<int?>("SELECT platform.audit_add_periods($1)", [months], cancellationToken);
        if (added > 0)
            Log.Added(logger, added.Value);

        return added is not null;
    }

    public async Task<IReadOnlyList<AuditPeriod>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(List, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        List<AuditPeriod> periods = [];
        while (await reader.ReadAsync(cancellationToken))
            periods.Add(PeriodOf(reader.GetString(0)));

        return [.. periods.OrderBy(period => period.Starts)];
    }

    public Task<long> SizeAsync(AuditBranch branch, CancellationToken cancellationToken)
    {
        var name = NameOf(branch);
        string[] tables = IsOfEntries(branch)
            ? [$"audit_entries_{name}", $"audit_targets_{name}"]
            : [$"audit_origins_{name}"];
        return RunAsync<long>(Size, [tables], cancellationToken);
    }

    public Task<DateTimeOffset?> OldestAsync(AuditBranch branch, CancellationToken cancellationToken) =>
        RunAsync<DateTimeOffset?>(
            IsOfEntries(branch)
                ? "SELECT min(occurred_at) FROM platform.audit_entries WHERE stream = $1"
                : "SELECT min(occurred_at) FROM platform.audit_origins WHERE part = $1",
            [NameOf(branch)],
            cancellationToken
        );

    public Task<long> CountAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken) =>
        RunAsync<long>(
            IsOfEntries(branch)
                ? "SELECT count(*) FROM platform.audit_entries WHERE stream = $1 AND occurred_at >= $2 AND occurred_at < $3"
                : "SELECT count(*) FROM platform.audit_origins WHERE part = $1 AND occurred_at >= $2 AND occurred_at < $3",
            [NameOf(branch), Midnight(starts), Midnight(EndOf(branch, starts))],
            cancellationToken
        );

    public async Task<bool> DropAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken) =>
        await RunAsync<bool?>("SELECT platform.audit_drop_period($1, $2)", [NameOf(branch), starts], cancellationToken)
            is not null;

    public async Task<long> DropSpareAsync(
        AuditBranch branch,
        DateTimeOffset before,
        CancellationToken cancellationToken
    )
    {
        var dropped = await RunAsync<long>(
            "SELECT platform.audit_drop_spare($1, $2)",
            [NameOf(branch), before.ToUniversalTime()],
            cancellationToken
        );
        if (dropped > 0)
            Log.SpareEnded(logger, dropped, branch);

        return dropped;
    }

    private static bool IsOfEntries(AuditBranch branch) => branch is AuditBranch.Activity or AuditBranch.Access;

    private static string NameOf(AuditBranch branch) => Naming.SnakeCase(branch.ToString());

    private static DateOnly EndOf(AuditBranch branch, DateOnly starts) =>
        branch == AuditBranch.Address ? starts.AddDays(7) : starts.AddMonths(1);

    private static DateTimeOffset Midnight(DateOnly day) => new(day, TimeOnly.MinValue, TimeSpan.Zero);

    /// <summary>A period says what it is in its name: <c>audit_entries_activity_202612</c>.</summary>
    private static AuditPeriod PeriodOf(string table)
    {
        var parts = table.Split('_');
        var day = parts[^1].Length == 6 ? parts[^1] + "01" : parts[^1];
        return new(
            Enum.Parse<AuditBranch>(parts[^2], ignoreCase: true),
            DateOnly.ParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture)
        );
    }

    /// <summary>
    /// Runs one statement and gives its value. It gives none when the audit was in use without a pause: that is no failure,
    /// and the next run asks again.
    /// </summary>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Every statement is a constant of this class."
    )]
    private async Task<T?> RunAsync<T>(string sql, object[] values, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        // A month of entries is counted whole, and nobody waits for it.
        command.CommandTimeout = 0;
        foreach (var value in values)
            command.Parameters.Add(new() { Value = value });

        try
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            return await reader.IsDBNullAsync(0, cancellationToken)
                ? default
                : await reader.GetFieldValueAsync<T>(0, cancellationToken);
        }
        catch (PostgresException exception)
            when (string.Equals(exception.SqlState, PostgresErrorCodes.LockNotAvailable, StringComparison.Ordinal))
        {
            Log.InUse(logger, exception);
            return default;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "The audit has room for {Added} periods more.")]
        public static partial void Added(ILogger logger, int added);

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "{Dropped} of {Branch} that had fitted in no period of the audit were over, and are gone."
        )]
        public static partial void SpareEnded(ILogger logger, long dropped, AuditBranch branch);

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "The audit was in use without a pause, and its periods were left for the next run."
        )]
        public static partial void InUse(ILogger logger, Exception exception);
    }
}
