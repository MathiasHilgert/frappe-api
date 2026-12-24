using System.Diagnostics;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Adds an entry in a transaction of its own, on a connection of its own.</summary>
internal sealed class AuditStore(NpgsqlDataSource dataSource, AuditWriter writer)
{
    private const string Close =
        $"DELETE FROM {PlatformSchema.Name}.{PlatformSchema.AuditTallies} WHERE id = $1 AND note = $2";

    public async Task AddAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await AddAsync(connection, transaction, entry, cancellationToken);
    }

    /// <summary>
    /// Ends a tally and adds the entry that tells it: both or neither, so it is told once. One that somebody else ended, or
    /// whose note is another by now because whoever it names was erased, is left alone.
    /// </summary>
    /// <returns>Whether it was told here.</returns>
    public async Task<bool> TellAsync(AuditTally tally, AuditEntry entry, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var close = new NpgsqlCommand(Close, connection, transaction))
        {
            close.Parameters.Add(new() { Value = tally.Id });
            close.Parameters.Add(new() { Value = tally.Note });
            if (await close.ExecuteNonQueryAsync(cancellationToken) == 0)
                return false;
        }

        await AddAsync(connection, transaction, entry, cancellationToken);
        return true;
    }

    private async Task AddAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AuditEntry entry,
        CancellationToken cancellationToken
    )
    {
        await using var batch = new NpgsqlBatch(connection, transaction);
        if (entry.TenantId is { } tenant)
        {
            var setTenant = new NpgsqlBatchCommand("SELECT set_config('app.tenant_id', $1, true)");
            setTenant.Parameters.Add(new NpgsqlParameter { Value = tenant.Value.ToString("D") });
            batch.BatchCommands.Add(setTenant);
        }

        writer.Add(batch, entry);
        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        Activity.Current?.SetTag(AuditTelemetry.EntryTag, entry.Id.ToString("D"));
        AuditTelemetry.WrittenApart(entry.Module, entry.Kind, entry.Result, entry.Bytes);
    }
}
