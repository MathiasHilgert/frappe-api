using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Reads what a seal covers, entry by entry, and digests it.</summary>
internal static class SealReader
{
    // Months in order, and in each one the transactions: what is late to commit has a later one, wherever its moment falls.
    private const string From = $"""
        SELECT {SealedEntry.Columns}, entry.tableoid::text || entry.ctid::text
        FROM platform.audit_entries AS entry
        LEFT JOIN platform.audit_targets AS target
          ON target.stream = entry.stream AND target.occurred_at = entry.occurred_at AND target.entry_id = entry.id
        LEFT JOIN platform.audit_origins AS address
          ON address.part = 'address' AND address.occurred_at = entry.occurred_at AND address.entry_id = entry.id
        LEFT JOIN platform.audit_origins AS device
          ON device.part = 'device' AND device.occurred_at = entry.occurred_at AND device.entry_id = entry.id
        """;

    private const string Order = """

        ORDER BY entry.stream, date_trunc('month', entry.occurred_at AT TIME ZONE 'UTC'), entry.position, entry.id,
          entry.occurred_at, entry.tableoid, entry.ctid, target.ordinal
        """;

    private const string OfTransactions =
        From
        + "\nWHERE entry.position >= $1::text::xid8 AND entry.position < $2::text::xid8 AND ($3::timestamptz IS NULL OR entry.occurred_at <= $3)"
        + Order;

    /// <summary>What there is where a seal says, as its parts would be.</summary>
    /// <param name="connection">Of the auditor.</param>
    /// <param name="transaction">The one it is read in.</param>
    /// <param name="seal">What says where.</param>
    /// <param name="until">
    /// Leaves out what is after this. A restored database gives again the numbers of the transactions of the one before, and
    /// what was written in it is not of these seals.
    /// </param>
    /// <param name="look">Is given each entry.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public static async Task<IReadOnlyList<SealPart>> DigestAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SealText seal,
        DateTimeOffset? until,
        Action<SealedEntry>? look,
        CancellationToken cancellationToken
    )
    {
        List<SealPart> parts = [];
        (string Stream, DateOnly Month)? current = null;
        var entries = 0L;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await foreach (var entry in EntriesAsync(connection, transaction, seal, until, cancellationToken))
        {
            var place = (entry.Stream, entry.Month);
            if (current is { } before && before != place)
                Close(before);

            current = place;
            entries++;
            hash.AppendData(entry.Finish());
            look?.Invoke(entry);
        }

        if (current is { } last)
            Close(last);

        return parts;

        void Close((string Stream, DateOnly Month) place)
        {
            parts.Add(new(place.Stream, place.Month, entries, Convert.ToBase64String(hash.GetHashAndReset())));
            entries = 0;
        }
    }

    private static async IAsyncEnumerable<SealedEntry> EntriesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SealText seal,
        DateTimeOffset? until,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        await using var command = CommandOf(seal, until, connection, transaction);
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        SealedEntry? entry = null;
        // The row itself and not its id: nothing stops the owner of the tables from giving two rows the same one.
        string? place = null;
        while (await row.ReadAsync(cancellationToken))
        {
            if (entry is not null && !string.Equals(place, row.GetString(SealedEntry.Width), StringComparison.Ordinal))
            {
                yield return entry;
                entry = null;
            }

            entry ??= SealedEntry.Start(row);
            place = row.GetString(SealedEntry.Width);
            entry.Add(row);
        }

        if (entry is not null)
            yield return entry;
    }

    // A month may be read whole, and nobody waits for an answer.
    private static NpgsqlCommand CommandOf(
        SealText seal,
        DateTimeOffset? until,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction
    ) =>
        new(OfTransactions, connection, transaction)
        {
            CommandTimeout = 0,
            Parameters =
            {
                new() { Value = Position(seal.From) },
                new() { Value = Position(seal.To) },
                new()
                {
                    NpgsqlDbType = NpgsqlDbType.TimestampTz,
                    Value = until is { } moment ? moment.UtcDateTime : DBNull.Value,
                },
            },
        };

    private static string Position(ulong position) => position.ToString(CultureInfo.InvariantCulture);
}
