using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Frappe.Platform.Messaging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Claims outbox rows with <c>FOR UPDATE SKIP LOCKED</c>, so relay replicas share the work without coordination:
/// a row held by one relay is invisible to the others until its transaction ends.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal sealed class PostgresOutboxStore(NpgsqlDataSource dataSource, TimeProvider time) : IOutboxStore
{
    public async ValueTask<int> RelayAsync(
        string moduleName,
        int batchSize,
        Func<IReadOnlyList<OutgoingMessage>, CancellationToken, ValueTask<IReadOnlyList<OutboxReceipt>>> publish,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(publish);
        var table = Sql.Table(moduleName, MessagingTables.Outbox);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var batch = await ClaimAsync(connection, transaction, table, batchSize, cancellationToken);
        if (batch.Count == 0)
            return 0;

        // A failure here rolls the claim back: the rows are published again, with the same message ids.
        var receipts = await publish(batch, cancellationToken);
        await MarkAsync(connection, transaction, table, receipts, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return batch.Count;
    }

    public async ValueTask AppendAsync(
        string moduleName,
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(messages);
        List<OutboxEntry> entries =
        [
            .. messages.Select(message => new OutboxEntry(moduleName, message.Envelope, message.Payload)),
        ];
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await OutboxWriter.WriteAsync(connection, transaction, entries, cancellationToken, keepExisting: true);
        await transaction.CommitAsync(cancellationToken);
    }

    public async ValueTask<OutboxBacklog> BacklogAsync(string moduleName, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            $"""
            SELECT min(occurred_at) FILTER (WHERE error IS NULL), count(*) FILTER (WHERE error IS NOT NULL)
            FROM {Sql.Table(moduleName, MessagingTables.Outbox)} WHERE published_at IS NULL
            """
        );
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        DateTimeOffset? oldest = await reader.IsDBNullAsync(0, cancellationToken)
            ? null
            : await reader.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken);
        return new OutboxBacklog(oldest, reader.GetInt64(1));
    }

    private static async ValueTask<List<OutgoingMessage>> ClaimAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string table,
        int batchSize,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            $"""
            SELECT id, tenant_id, subject, source, payload, occurred_at, correlation_id, causation_id, trace_parent,
                   aggregate_id, aggregate_version, expires_at, deliver_at, locale,
                   initiator_type, initiator_id
            FROM {table}
            WHERE published_at IS NULL AND error IS NULL
            ORDER BY id
            LIMIT $1
            FOR UPDATE SKIP LOCKED
            """,
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = batchSize });
        List<OutgoingMessage> batch = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            batch.Add(Read(reader));

        return batch;
    }

    /// <summary>The row as headers. A column that is NULL leaves its header out: the relay then sees a gap, or for
    /// the tenant of a global event, what its contract asks for.</summary>
    private static OutgoingMessage Read(NpgsqlDataReader row)
    {
        var id = row.GetGuid(0).ToString("D");
        Dictionary<string, string> headers = new(StringComparer.Ordinal)
        {
            [MessageHeaders.SpecVersion] = MessageEnvelope.SpecVersion,
            [MessageHeaders.Id] = id,
        };

        void Add(string header, int column, Func<int, string> read)
        {
            if (!row.IsDBNull(column))
                headers[header] = read(column);
        }

        string Time(int column) =>
            row.GetFieldValue<DateTimeOffset>(column).ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

        Add(MessageHeaders.TenantId, 1, column => row.GetGuid(column).ToString("D"));
        Add(MessageHeaders.Type, 2, row.GetString);
        Add(MessageHeaders.Source, 3, row.GetString);
        Add(MessageHeaders.Time, 5, Time);
        Add(MessageHeaders.CorrelationId, 6, row.GetString);
        Add(MessageHeaders.CausationId, 7, row.GetString);
        Add(MessageHeaders.TraceParent, 8, row.GetString);
        Add(MessageHeaders.AggregateId, 9, row.GetString);
        Add(MessageHeaders.AggregateVersion, 10, column => row.GetInt64(column).ToString(CultureInfo.InvariantCulture));
        Add(MessageHeaders.ExpiresAt, 11, Time);
        Add(MessageHeaders.DeliverAt, 12, Time);
        Add(MessageHeaders.Locale, 13, row.GetString);
        Add(MessageHeaders.InitiatorType, 14, row.GetString);
        Add(MessageHeaders.InitiatorId, 15, row.GetString);
        return new OutgoingMessage(id, row.GetString(2), headers, row.GetString(4));
    }

    private async ValueTask MarkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string table,
        IReadOnlyList<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    )
    {
        if (receipts.Count == 0)
            return;

        await using var batch = new NpgsqlBatch(connection, transaction);
        var published = receipts
            .Where(receipt => receipt.Refusal is null)
            .Select(receipt => Guid.Parse(receipt.Id))
            .ToArray();
        if (published.Length > 0)
        {
            var mark = new NpgsqlBatchCommand($"UPDATE {table} SET published_at = $1 WHERE id = ANY($2)");
            mark.Parameters.Add(new NpgsqlParameter { Value = time.GetUtcNow() });
            mark.Parameters.Add(new NpgsqlParameter { Value = published });
            batch.BatchCommands.Add(mark);
        }

        foreach (var refused in receipts.Where(receipt => receipt.Refusal is not null))
        {
            var mark = new NpgsqlBatchCommand($"UPDATE {table} SET error = $1 WHERE id = $2");
            mark.Parameters.Add(new NpgsqlParameter { Value = refused.Refusal });
            mark.Parameters.Add(new NpgsqlParameter { Value = Guid.Parse(refused.Id) });
            batch.BatchCommands.Add(mark);
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
    }
}
