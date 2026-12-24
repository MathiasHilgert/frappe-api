using System.Security.Cryptography;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// After a key rotation, protects with the current key what is personal in the audit, which no role may update: only the
/// auditor, and through a function that takes what was there. An old key may be retired once nothing has it.
/// </summary>
internal sealed partial class AuditReencryptor(
    AuditorConnections connections,
    PersonalDataProtector protector,
    ILogger<AuditReencryptor> logger
)
{
    internal const int BatchSize = 500;

    // Two ranges of one index: asked as a difference, it would read every entry there is each night.
    private const string SelectEntries = """
        SELECT stream, occurred_at, id, tenant_id, actor_name, reason FROM platform.audit_entries
        WHERE (split_part(coalesce(actor_name, reason), ':', 1) < $1 OR split_part(coalesce(actor_name, reason), ':', 1) > $1)
          AND NOT id = ANY($2)
        LIMIT 500
        """;

    private const string SelectOrigins = """
        SELECT part, occurred_at, entry_id, tenant_id, value FROM platform.audit_origins
        WHERE (split_part(value, ':', 1) < $1 OR split_part(value, ':', 1) > $1) AND NOT entry_id = ANY($2)
        LIMIT 500
        """;

    /// <summary>Renews them all, in batches.</summary>
    /// <returns>
    /// How many no configured key reads, and whether somebody held one all along, such as an erasure that is still running.
    /// Both are left as they are.
    /// </returns>
    public async Task<(int Unreadable, bool IsHeld)> ReencryptAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var entries = await RenewAsync(connection, SelectEntries, EntryOf, StoreEntriesAsync, cancellationToken);
        var origins = await RenewAsync(connection, SelectOrigins, OriginOf, StoreOriginsAsync, cancellationToken);
        return (entries.Unreadable + origins.Unreadable, entries.IsHeld || origins.IsHeld);
    }

    private static Row EntryOf(NpgsqlDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetFieldValue<DateTimeOffset>(1),
            reader.GetGuid(2),
            reader.IsDBNull(3) ? null : reader.GetGuid(3),
            [
                (AuditSchema.Entries, "actor_name", reader.IsDBNull(4) ? null : reader.GetString(4)),
                (AuditSchema.Entries, "reason", reader.IsDBNull(5) ? null : reader.GetString(5)),
            ]
        );

    private static Row OriginOf(NpgsqlDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetFieldValue<DateTimeOffset>(1),
            reader.GetGuid(2),
            reader.IsDBNull(3) ? null : reader.GetGuid(3),
            [(AuditSchema.Origins, reader.GetString(0), reader.GetString(4))]
        );

    private static Task<long> StoreEntriesAsync(
        NpgsqlConnection connection,
        IReadOnlyList<(Row Row, string?[] Renewed)> batch,
        CancellationToken cancellationToken
    ) =>
        StoreAsync(
            connection,
            "SELECT platform.audit_renew_entries($1, $2, $3, $4, $5, $6, $7)",
            batch,
            [
                [.. batch.Select(one => one.Row.Values[0].Stored)],
                [.. batch.Select(one => one.Renewed[0])],
                [.. batch.Select(one => one.Row.Values[1].Stored)],
                [.. batch.Select(one => one.Renewed[1])],
            ],
            cancellationToken
        );

    private static Task<long> StoreOriginsAsync(
        NpgsqlConnection connection,
        IReadOnlyList<(Row Row, string?[] Renewed)> batch,
        CancellationToken cancellationToken
    ) =>
        StoreAsync(
            connection,
            "SELECT platform.audit_renew_origins($1, $2, $3, $4, $5)",
            batch,
            [
                [.. batch.Select(one => one.Row.Values[0].Stored)],
                [.. batch.Select(one => one.Renewed[0])],
            ],
            cancellationToken
        );

    private static async Task<long> StoreAsync(
        NpgsqlConnection connection,
        string sql,
        IReadOnlyList<(Row Row, string?[] Renewed)> batch,
        string?[][] columns,
        CancellationToken cancellationToken
    )
    {
#pragma warning disable CA2100 // One of two constants.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        command.Parameters.Add(new() { Value = batch.Select(one => one.Row.Place).ToArray() });
        command.Parameters.Add(new() { Value = batch.Select(one => one.Row.At).ToArray() });
        command.Parameters.Add(new() { Value = batch.Select(one => one.Row.Id).ToArray() });
        foreach (var column in columns)
            command.Parameters.Add(new() { Value = column, NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text });

        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private async Task<(int Unreadable, bool IsHeld)> RenewAsync(
        NpgsqlConnection connection,
        string sql,
        Func<NpgsqlDataReader, Row> read,
        Func<NpgsqlConnection, IReadOnlyList<(Row Row, string?[] Renewed)>, CancellationToken, Task<long>> store,
        CancellationToken cancellationToken
    )
    {
        // Left out of the next batches, or a batch of them would be read again for ever.
        HashSet<Guid> unreadable = [];
        while (true)
        {
            var rows = await ReadAsync(connection, sql, unreadable, read, cancellationToken);
            List<(Row Row, string?[] Renewed)> batch = [];
            foreach (var row in rows)
            {
                if (Renew(row) is { } values)
                    batch.Add((row, values));
                else
                    unreadable.Add(row.Id);
            }

            var renewed = batch.Count == 0 ? 0 : await store(connection, batch, cancellationToken);
            if (rows.Count < BatchSize && renewed == batch.Count)
                return (unreadable.Count, IsHeld: false);

            // Somebody has every one that is left. The next run finds them.
            if (batch.Count > 0 && renewed == 0)
                return (unreadable.Count, IsHeld: true);
        }
    }

    private async Task<List<Row>> ReadAsync(
        NpgsqlConnection connection,
        string sql,
        HashSet<Guid> unreadable,
        Func<NpgsqlDataReader, Row> read,
        CancellationToken cancellationToken
    )
    {
#pragma warning disable CA2100 // One of two constants.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        command.Parameters.Add(new() { Value = protector.CurrentKeyId });
        command.Parameters.Add(new() { Value = unreadable.ToArray() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        List<Row> rows = [];
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(read(reader));

        return rows;
    }

    private string?[]? Renew(Row row)
    {
        try
        {
            return [.. row.Values.Select(value => Renew(row, value))];
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            Log.Unreadable(logger, exception, row.Id);
            return null;
        }
    }

    private string? Renew(Row row, (string Table, string Column, string? Stored) value)
    {
        if (value.Stored is null)
            return null;

        var tenant = row.TenantId ?? PersonalDataProtector.NoTenant;
        PersonalLocation place = new($"{PlatformSchema.Name}.{value.Table}", value.Column, row.Id.ToString("D"));
        return protector.Protect(tenant, place, protector.Unprotect(tenant, place, value.Stored));
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "What is personal in the entry {Entry} of the audit cannot be decrypted with any configured key; it was left as it is."
        )]
        public static partial void Unreadable(ILogger logger, Exception exception, Guid entry);
    }

    /// <summary>An entry, or an origin of one, with what an older key protects.</summary>
    /// <param name="Place">Its stream or its part, which its key starts with.</param>
    /// <param name="At">When it was.</param>
    /// <param name="Id">The entry.</param>
    /// <param name="TenantId">Whose it is, which its key is derived from.</param>
    /// <param name="Values">Each value, and where it is.</param>
    private sealed record Row(
        string Place,
        DateTimeOffset At,
        Guid Id,
        Guid? TenantId,
        (string Table, string Column, string? Stored)[] Values
    );
}
