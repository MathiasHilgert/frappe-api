using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Messaging;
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
    /// <summary>The most messages of one statement, which holds the payload of all of them.</summary>
    public const int MostTogether = 1000;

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

        foreach (var module in entries.GroupBy(entry => entry.Schema, StringComparer.Ordinal))
        {
            foreach (var together in module.Chunk(MostTogether))
                batch.BatchCommands.Add(InsertOf(module.Key, together, keepExisting));
        }

        batch.BatchCommands.Add(new NpgsqlBatchCommand($"SELECT pg_notify('{MessagingTables.Channel}', '')"));
    }

    private static NpgsqlBatchCommand InsertOf(string schema, OutboxEntry[] entries, bool keepExisting)
    {
        var envelopes = Array.ConvertAll(entries, entry => entry.Envelope);
        var insert = new NpgsqlBatchCommand(
            $"""
            INSERT INTO {Sql.Table(schema, MessagingTables.Outbox)}
              (id, tenant_id, subject, source, payload, occurred_at, correlation_id, causation_id, trace_parent,
               aggregate_id, aggregate_version, expires_at, deliver_at, locale,
               initiator_type, initiator_id)
            SELECT * FROM unnest($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16)
            {(keepExisting ? "ON CONFLICT (id) DO NOTHING" : string.Empty)}
            """
        );

        void Column<T>(NpgsqlDbType type, Converter<MessageEnvelope, T> value) =>
            insert.Parameters.Add(
                new() { Value = Array.ConvertAll(envelopes, value), NpgsqlDbType = NpgsqlDbType.Array | type }
            );

        Column(NpgsqlDbType.Uuid, envelope => Guid.Parse(envelope.Id));
        Column(NpgsqlDbType.Uuid, envelope => envelope.TenantId?.Value);
        Column(NpgsqlDbType.Text, envelope => envelope.Type);
        Column(NpgsqlDbType.Text, envelope => envelope.Source);
        insert.Parameters.Add(
            new()
            {
                Value = Array.ConvertAll(entries, entry => entry.Payload),
                NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text,
            }
        );
        Column(NpgsqlDbType.TimestampTz, envelope => envelope.Time);
        Column(NpgsqlDbType.Text, envelope => envelope.CorrelationId);
        Column(NpgsqlDbType.Text, envelope => envelope.CausationId);
        Column(NpgsqlDbType.Text, envelope => envelope.TraceParent);
        Column(NpgsqlDbType.Text, envelope => envelope.AggregateId);
        Column(NpgsqlDbType.Bigint, envelope => envelope.AggregateVersion);
        Column(NpgsqlDbType.TimestampTz, envelope => envelope.ExpiresAt);
        Column(NpgsqlDbType.TimestampTz, envelope => envelope.DeliverAt);
        Column(NpgsqlDbType.Text, envelope => envelope.Locale?.Value);
        Column(NpgsqlDbType.Text, envelope => envelope.Initiator?.Type);
        Column(NpgsqlDbType.Text, envelope => envelope.Initiator?.Id);
        return insert;
    }
}
