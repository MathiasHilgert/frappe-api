using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Frappe.Platform.Messaging;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Claims outbox rows in one short statement, so relay replicas share the work without coordination and none holds a
/// connection while it publishes. <c>SKIP LOCKED</c> keeps two claims made at once apart; the lease written on the row
/// keeps the later ones away.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal sealed class PostgresOutboxStore(NpgsqlDataSource dataSource, TimeProvider time) : IOutboxStore
{
    public async ValueTask<OutboxClaim> ClaimAsync(
        string moduleName,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken
    )
    {
        var table = Sql.Table(moduleName, MessagingTables.Outbox);
        var now = time.GetUtcNow();
        var claim = Guid.NewGuid();
        await using var command = dataSource.CreateCommand(
            $"""
            UPDATE {table} SET claim_id = $1, claimed_until = $2
            WHERE id = ANY(ARRAY(
                SELECT id FROM {table}
                WHERE published_at IS NULL AND error IS NULL AND (claimed_until IS NULL OR claimed_until <= $3)
                ORDER BY id
                LIMIT $4
                FOR UPDATE SKIP LOCKED))
            RETURNING id, tenant_id, subject, source, payload, occurred_at, correlation_id, causation_id, trace_parent,
                      aggregate_id, aggregate_version, expires_at, deliver_at, locale,
                      initiator_type, initiator_id
            """
        );
        command.Parameters.Add(new NpgsqlParameter { Value = claim });
        command.Parameters.Add(new NpgsqlParameter { Value = now + lease });
        command.Parameters.Add(new NpgsqlParameter { Value = now });
        command.Parameters.Add(new NpgsqlParameter { Value = batchSize });
        List<OutgoingMessage> batch = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            batch.Add(Read(reader));

        // An UPDATE returns its rows in no order. The oldest is sent first, although nobody is promised it arrives so.
        batch.Sort((one, other) => string.CompareOrdinal(one.Id, other.Id));
        return new OutboxClaim(claim, batch);
    }

    public async ValueTask SettleAsync(
        string moduleName,
        OutboxClaim claim,
        IReadOnlyCollection<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(receipts);
        var refusals = receipts
            .Where(receipt => receipt.Refusal is not null)
            .ToDictionary(receipt => receipt.Id, receipt => receipt.Refusal, StringComparer.Ordinal);
        var published = receipts
            .Where(receipt => receipt.Refusal is null)
            .Select(receipt => receipt.Id)
            .ToHashSet(StringComparer.Ordinal);

        // One statement for the whole batch: what has no receipt only loses its claim. A row that is published already
        // stays so: a relay from before the claims, which runs while this version replaces it, does not see them.
        await using var command = dataSource.CreateCommand(
            $"""
            UPDATE {Sql.Table(moduleName, MessagingTables.Outbox)} AS row
            SET claim_id = NULL, claimed_until = NULL,
                published_at = CASE WHEN outcome.published THEN $1 END, error = outcome.refusal
            FROM unnest($2, $3, $4) AS outcome (id, published, refusal)
            WHERE row.id = outcome.id AND row.claim_id = $5
              AND row.published_at IS NULL AND row.error IS NULL
            """
        );
        command.Parameters.Add(new NpgsqlParameter { Value = time.GetUtcNow() });
        command.Parameters.Add(
            new NpgsqlParameter { Value = claim.Messages.Select(message => Guid.Parse(message.Id)).ToArray() }
        );
        command.Parameters.Add(
            new NpgsqlParameter { Value = claim.Messages.Select(message => published.Contains(message.Id)).ToArray() }
        );
        command.Parameters.Add(
            new NpgsqlParameter
            {
                Value = claim.Messages.Select(message => refusals.GetValueOrDefault(message.Id)).ToArray(),
                NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text,
            }
        );
        command.Parameters.Add(new NpgsqlParameter { Value = claim.Id });
        await command.ExecuteNonQueryAsync(cancellationToken);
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
}
