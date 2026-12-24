using System.Diagnostics.CodeAnalysis;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Messaging;

[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal static class OutboxWriter
{
    /// <summary>Inserts the entries in the unit of work's transaction and notifies the relay, which hears it at commit.</summary>
    public static async ValueTask WriteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyList<OutboxEntry> entries,
        CancellationToken cancellationToken,
        bool keepExisting = false
    )
    {
        if (entries.Count == 0)
            return;

        await using var batch = new NpgsqlBatch(connection, transaction);
        Add(batch, entries, keepExisting);
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Adds the entries to the statements that end a unit of work, and the notice to the relay after them.</summary>
    public static void Add(NpgsqlBatch batch, IReadOnlyList<OutboxEntry> entries, bool keepExisting = false)
    {
        if (entries.Count == 0)
            return;

        foreach (var entry in entries)
        {
            var envelope = entry.Envelope;
            var insert = new NpgsqlBatchCommand(
                $"""
                INSERT INTO {Sql.Table(entry.Schema, MessagingTables.Outbox)}
                  (id, tenant_id, subject, source, payload, occurred_at, correlation_id, causation_id, trace_parent,
                   aggregate_id, aggregate_version, expires_at, deliver_at, locale,
                   initiator_type, initiator_id)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16)
                {(keepExisting ? "ON CONFLICT (id) DO NOTHING" : string.Empty)}
                """
            );
            insert.Parameters.Add(new NpgsqlParameter { Value = Guid.Parse(envelope.Id) });
            insert.Parameters.Add(Sql.Tenant(envelope.TenantId));
            insert.Parameters.Add(new NpgsqlParameter { Value = envelope.Type });
            insert.Parameters.Add(new NpgsqlParameter { Value = envelope.Source });
            insert.Parameters.Add(new NpgsqlParameter { Value = entry.Payload });
            insert.Parameters.Add(new NpgsqlParameter { Value = envelope.Time });
            insert.Parameters.Add(new NpgsqlParameter { Value = envelope.CorrelationId });
            insert.Parameters.Add(Nullable(envelope.CausationId, NpgsqlDbType.Text));
            insert.Parameters.Add(Nullable(envelope.TraceParent, NpgsqlDbType.Text));
            insert.Parameters.Add(Nullable(envelope.AggregateId, NpgsqlDbType.Text));
            insert.Parameters.Add(Nullable(envelope.AggregateVersion, NpgsqlDbType.Bigint));
            insert.Parameters.Add(Nullable(envelope.ExpiresAt, NpgsqlDbType.TimestampTz));
            insert.Parameters.Add(Nullable(envelope.DeliverAt, NpgsqlDbType.TimestampTz));
            insert.Parameters.Add(Nullable(envelope.Locale?.Value, NpgsqlDbType.Text));
            insert.Parameters.Add(Nullable(envelope.Initiator?.Type, NpgsqlDbType.Text));
            insert.Parameters.Add(Nullable(envelope.Initiator?.Id, NpgsqlDbType.Text));
            batch.BatchCommands.Add(insert);
        }

        batch.BatchCommands.Add(new NpgsqlBatchCommand($"SELECT pg_notify('{MessagingTables.Channel}', '')"));
    }

    private static NpgsqlParameter Nullable(object? value, NpgsqlDbType type) =>
        new() { Value = value ?? DBNull.Value, NpgsqlDbType = type };
}
