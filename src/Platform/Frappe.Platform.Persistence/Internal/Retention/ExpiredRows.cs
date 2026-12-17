using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>
/// Deletes old rows in short transactions and up to a limit per tick: no long lock, no long transaction, and what is
/// left waits for the next tick.
/// </summary>
internal sealed class ExpiredRows(NpgsqlDataSource dataSource)
{
    internal const int BatchSize = 1000;
    internal const int MaxBatches = 50;

    /// <param name="table">The quoted, schema-qualified table.</param>
    /// <param name="condition">What makes a row old. <c>$1</c> is <paramref name="before"/>.</param>
    /// <param name="before">The cutoff.</param>
    /// <param name="tenant">The tenant whose rows these are, for a table under row-level security.</param>
    /// <param name="cancellationToken">Stops between two batches.</param>
    /// <summary>Deletes the rows of a table that match a condition.</summary>
    public async Task DeleteAsync(
        string table,
        string condition,
        DateTimeOffset before,
        TenantId? tenant,
        CancellationToken cancellationToken
    )
    {
        var deleted = 0;
        for (var batch = 0; batch < MaxBatches; batch++)
        {
            var count = await DeleteBatchAsync(table, condition, before, tenant, cancellationToken);
            deleted += count;
            if (count < BatchSize)
            {
                RetentionTelemetry.Record(table, deleted, behind: false);
                return;
            }
        }

        RetentionTelemetry.Record(table, deleted, behind: true);
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only a quoted table name and a constant condition are interpolated. Every value is a parameter."
    )]
    private async Task<int> DeleteBatchAsync(
        string table,
        string condition,
        DateTimeOffset before,
        TenantId? tenant,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (tenant is { } owner)
        {
            await using var setTenant = new NpgsqlCommand(
                "SELECT set_config('app.tenant_id', $1, true)",
                connection,
                transaction
            );
            setTenant.Parameters.Add(new NpgsqlParameter { Value = owner.Value.ToString("D") });
            await setTenant.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var command = new NpgsqlCommand(
            $"DELETE FROM {table} WHERE ctid = ANY(ARRAY(SELECT ctid FROM {table} WHERE {condition} LIMIT {BatchSize} FOR UPDATE SKIP LOCKED))",
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = before });
        var count = await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return count;
    }
}
