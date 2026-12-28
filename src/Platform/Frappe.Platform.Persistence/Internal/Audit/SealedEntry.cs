using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// An entry as it is sealed: every column that never changes. What is personal is there by its proof, which stays when the
/// text goes, so a person who is erased breaks nothing.
/// </summary>
internal sealed class SealedEntry
{
    /// <summary>The columns, in the order they are digested. A new one goes at the end, and with another version of the text.</summary>
    public const string Columns = $"""
        entry.stream, entry.occurred_at, entry.id, entry.kind, entry.result, entry.tenant_id, entry.module, entry.action,
        entry.operation_id, entry.correlation_id, entry.session_id, entry.actor_type, entry.actor_id, entry.initiator_type,
        entry.initiator_id, entry.repeated, entry.position::text, entry.actor_name_proof, entry.reason_proof,
        entry.address_proof, entry.device_proof,
        target.ordinal, target.tenant_id, target.type, target.id, target.name, target.change, target.fields::text,
        entry.actor_name, entry.actor_name_salt, entry.reason, entry.reason_salt,
        address.value, address.salt, device.value, device.salt, address.tenant_id, device.tenant_id,
        target.content_proof, target.name IS NULL AND target.fields IS NULL AND target.content_salt IS NULL,
        target.content_proof = {AuditSchema.ContentProof}
        """;

    public const int FirstOfTarget = 21;
    public const int LastOfTarget = 27;

    /// <summary>How many columns there are.</summary>
    public const int Width = 41;

    private const int FirstOfPersonal = 28;
    private const int NameOfTarget = 25;
    private const int ChangeOfTarget = 26;
    private const int ContentProof = 38;

    /// <summary>A length no value has: what follows is what proves the name and the fields, and not them.</summary>
    private const int Proved = -2;

    private readonly IncrementalHash _hash;

    private SealedEntry(IncrementalHash hash) => _hash = hash;

    public required string Stream { get; init; }

    public required DateTimeOffset At { get; init; }

    public required Guid Id { get; init; }

    /// <summary>The transaction that wrote it.</summary>
    public required ulong Position { get; init; }

    public required Guid? TenantId { get; init; }

    public required string ActorType { get; init; }

    public required string? ActorId { get; init; }

    /// <summary>What it is about, by id.</summary>
    public List<string> TargetIds { get; } = [];

    /// <summary>
    /// Whether what says where it was done from is of its tenant. That is who may read it, and no digest says so.
    /// </summary>
    public required bool IsOriginOfItsTenant { get; init; }

    /// <summary>What is personal: its column, what is stored, its salt and its proof.</summary>
    public required IReadOnlyList<(string Column, string? Stored, byte[]? Salt, byte[]? Proof)> Personal { get; init; }

    /// <summary>
    /// What may be emptied of the things it is about, by their place: whether it is empty, and whether it is what its proof
    /// says. One with no proof is not here: its text is in the digest.
    /// </summary>
    public List<(int Ordinal, bool IsEmpty, bool IsProved)> Contents { get; } = [];

    public DateOnly Month => new(At.UtcDateTime.Year, At.UtcDateTime.Month, 1);

    /// <summary>Starts one from the first of its rows: there is one row for each thing it is about.</summary>
    public static SealedEntry Start(NpgsqlDataReader row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var column = 0; column < FirstOfTarget; column++)
            Append(hash, row, column);

        (string Column, string? Stored, byte[]? Salt, byte[]? Proof) Of(string name, int stored, int proof) =>
            (name, TextAt(row, stored), BytesAt(row, stored + 1), BytesAt(row, proof));
        var tenantId = IdAt(row, 5);
        return new(hash)
        {
            Stream = row.GetString(0),
            At = row.GetFieldValue<DateTimeOffset>(1),
            Id = row.GetGuid(2),
            Position = ulong.Parse(row.GetString(16), CultureInfo.InvariantCulture),
            TenantId = tenantId,
            IsOriginOfItsTenant =
                (row.IsDBNull(FirstOfPersonal + 4) || IdAt(row, FirstOfPersonal + 8) == tenantId)
                && (row.IsDBNull(FirstOfPersonal + 6) || IdAt(row, FirstOfPersonal + 9) == tenantId),
            ActorType = row.GetString(11),
            ActorId = TextAt(row, 12),
            Personal =
            [
                Of("actor_name", FirstOfPersonal, 17),
                Of("reason", FirstOfPersonal + 2, 18),
                Of("address", FirstOfPersonal + 4, 19),
                Of("device", FirstOfPersonal + 6, 20),
            ],
        };
    }

    /// <summary>Adds what one of its rows says of a thing, if it is about any.</summary>
    public void Add(NpgsqlDataReader row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.IsDBNull(FirstOfTarget))
            return;

        if (row.IsDBNull(ContentProof))
        {
            for (var column = FirstOfTarget; column <= LastOfTarget; column++)
                Append(_hash, row, column);
        }
        else
        {
            for (var column = FirstOfTarget; column < NameOfTarget; column++)
                Append(_hash, row, column);

            Append(_hash, Proved);
            Append(_hash, row, ContentProof);
            Append(_hash, row, ChangeOfTarget);
            var isProved = !row.IsDBNull(ContentProof + 2) && row.GetBoolean(ContentProof + 2);
            Contents.Add((row.GetInt32(FirstOfTarget), row.GetBoolean(ContentProof + 1), isProved));
        }

        TargetIds.Add(row.GetString(FirstOfTarget + 3));
    }

    public byte[] Finish()
    {
        using (_hash)
            return _hash.GetHashAndReset();
    }

    private static string? TextAt(NpgsqlDataReader row, int column) =>
        row.IsDBNull(column) ? null : row.GetString(column);

    private static Guid? IdAt(NpgsqlDataReader row, int column) => row.IsDBNull(column) ? null : row.GetGuid(column);

    private static byte[]? BytesAt(NpgsqlDataReader row, int column) =>
        row.IsDBNull(column) ? null : row.GetFieldValue<byte[]>(column);

    /// <summary>
    /// Each value goes with its length, and none with a length no value has: two rows that say different things never give
    /// the same bytes.
    /// </summary>
    private static void Append(IncrementalHash hash, NpgsqlDataReader row, int column)
    {
        if (row.IsDBNull(column))
        {
            Append(hash, -1);
            return;
        }

        var bytes = row.GetValue(column) switch
        {
            string text => Encoding.UTF8.GetBytes(text),
            Guid id => id.ToByteArray(bigEndian: true),
            byte[] raw => raw,
            int number => BitConverter.GetBytes(BinaryPrimitives.ReverseEndianness(number)),
            DateTime moment => Encoding.ASCII.GetBytes(moment.ToUniversalTime().ToString("O", null)),
            var other => throw new InvalidOperationException($"A {other.GetType().Name} has no place in a seal."),
        };
        Append(hash, bytes.Length);
        hash.AppendData(bytes);
    }

    private static void Append(IncrementalHash hash, int length)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, length);
        hash.AppendData(bytes);
    }
}
