using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Reads entries with SQL of its own. Whose they are is for the policies of the role that asks, and only the auditor, who
/// reads those of everybody, says it. The first statement names the entries first, as every one that touches the audit does.
/// </summary>
internal sealed partial class AuditLogReader(PersonalDataProtector protector, ILogger<AuditLogReader> logger)
{
    /// <summary>
    /// How many things of an entry a list shows, besides the first one it was filtered by. A bulk change touches a thousand.
    /// </summary>
    internal const int TargetsInAList = 20;

    /// <summary>How many it shows of one entry asked for by its id.</summary>
    internal const int TargetsOfOne = 1000;

    private const string Columns = """
        entry.stream, entry.occurred_at, entry.id, entry.kind, entry.result, entry.action, entry.operation_id,
        entry.actor_type, entry.actor_id, entry.actor_name, entry.initiator_type, entry.initiator_id, entry.reason,
        entry.repeated, entry.tenant_id,
        (SELECT origin.value FROM platform.audit_origins AS origin
         WHERE origin.part = 'device' AND origin.occurred_at = entry.occurred_at AND origin.entry_id = entry.id) AS device
        """;

    private const string Address = """
        (SELECT origin.value FROM platform.audit_origins AS origin
         WHERE origin.part = 'address' AND origin.occurred_at = entry.occurred_at AND origin.entry_id = entry.id) AS address
        """;

    // A role that may not read it is not made to look for it.
    private const string NoAddress = "NULL::text AS address";

    private const string SelectTargets = """
        SELECT wanted.place, target.type, target.id, target.name, target.change, target.fields::text, total.count
        FROM unnest($1::text[], $2::timestamptz[], $3::uuid[]) WITH ORDINALITY AS wanted (stream, occurred_at, id, place)
        JOIN LATERAL (
            SELECT max(ordinal) + 1 AS count FROM platform.audit_targets AS one
            WHERE one.stream = wanted.stream AND one.occurred_at = wanted.occurred_at AND one.entry_id = wanted.id
        ) AS total ON true
        JOIN platform.audit_targets AS target
          ON target.stream = wanted.stream AND target.occurred_at = wanted.occurred_at AND target.entry_id = wanted.id
        WHERE target.ordinal < $4 OR target.ordinal = (
            SELECT min(ordinal) FROM platform.audit_targets AS asked
            WHERE asked.stream = wanted.stream AND asked.occurred_at = wanted.occurred_at AND asked.entry_id = wanted.id
              AND asked.type = $5 AND ($6 IS NULL OR asked.id = $6)
        )
        ORDER BY wanted.place, target.ordinal
        """;

    // A name is personal, so an entry keeps only the one of whoever did it. Here is the last they had.
    private const string SelectNames = NamesFrom + " AND entry.tenant_id = $3" + LastOfEach;

    // No index finds a tenant that may be null, so what is of none is asked for apart.
    private const string SelectNamesOfNoTenant = NamesFrom + " AND entry.tenant_id IS NULL" + LastOfEach;

    private const string NamesFrom = """
        SELECT wanted.type, wanted.id, named.id, named.actor_name
        FROM unnest($1::text[], $2::text[]) AS wanted (type, id)
        CROSS JOIN LATERAL (
            SELECT entry.id, entry.actor_name FROM platform.audit_entries AS entry
            WHERE entry.actor_type = wanted.type AND entry.actor_id = wanted.id AND entry.actor_name IS NOT NULL
        """;

    private const string LastOfEach = " ORDER BY entry.occurred_at DESC, entry.id DESC LIMIT 1) AS named";

    /// <summary>
    /// An entry that tells a repetition has the id of when it began and the moment it ended, which is at most the longest
    /// window later. Any other has both of the same moment.
    /// </summary>
    private static readonly TimeSpan LongestRepetition = TimeSpan.FromHours(2);

    /// <summary>At most <paramref name="take"/> entries, the newest first, after the place <paramref name="after"/>.</summary>
    public async Task<IReadOnlyList<AuditLogEntry>> ListAsync(
        AuditRead read,
        AuditLogFilter filter,
        AuditPlace? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        if (filter.Kinds.Count == 0)
            return [];

        Statement statement = new(read.Reach);
        if (after is { } last)
            statement.Where($"(entry.occurred_at, entry.id) < ({statement.Add(last.At)}, {statement.Add(last.Id)})");

        Restrict(statement, filter);
        return await ReadAsync(
            read,
            statement,
            statement.Newest(ActorOf(statement, filter), take),
            (filter.EntryId is null ? TargetsInAList : TargetsOfOne, filter.TargetType, filter.TargetId),
            cancellationToken
        );
    }

    public async Task<AuditLogEntry?> FindAsync(AuditRead read, Guid id, CancellationToken cancellationToken)
    {
        Statement statement = new(read.Reach);
        WhereIdIs(statement, id);
        var found = await ReadAsync(
            read,
            statement,
            statement.Newest([], take: 1),
            (TargetsOfOne, null, null),
            cancellationToken
        );
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>When an entry was, by its id: it narrows where to look to a few of the entries of a tenant.</summary>
    private static void WhereIdIs(Statement statement, Guid id)
    {
        var at = MomentOf(id);
        statement.Where($"entry.id = {statement.Add(id)}");
        statement.Where($"entry.occurred_at >= {statement.Add(at)}");
        statement.Where($"entry.occurred_at < {statement.Add(at + LongestRepetition)}");
    }

    /// <summary>The moment an id of the seventh version says it was made, to the millisecond.</summary>
    private static DateTimeOffset MomentOf(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        var milliseconds = 0L;
        foreach (var one in bytes[..6])
            milliseconds = (milliseconds << 8) | one;

        // An id somebody made up may say a year no calendar has.
        return DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(milliseconds, 253_000_000_000_000));
    }

    private static void Restrict(Statement statement, AuditLogFilter filter)
    {
        statement.Where($"entry.kind = ANY({statement.Add(filter.Kinds.Select(NameOf).ToArray())})");
        // The kind says the stream, and the stream leaves out half of the partitions.
        var streams = filter.Kinds.Select(StreamOf).Distinct(StringComparer.Ordinal).ToArray();
        if (streams.Length == 1)
            statement.Where($"entry.stream = {statement.Add(streams[0])}");

        if (filter.EntryId is { } entry)
            WhereIdIs(statement, entry);
        if (filter.From is { } from)
            statement.Where($"entry.occurred_at >= {statement.Add(from.ToUniversalTime())}");
        if (filter.To is { } to)
            statement.Where($"entry.occurred_at < {statement.Add(to.ToUniversalTime())}");
        if (filter.Action is { } action)
            statement.Where($"entry.action = {statement.Add(action)}");
        if (filter.Result is { } result)
            statement.Where($"entry.result = {statement.Add(NameOf(result))}");
        if (filter.OperationId is { } operation)
            statement.Where($"entry.operation_id = {statement.Add(operation)}");
        if (filter.TargetType is not { } type)
            return;

        var which = filter.TargetId is { } id ? $" AND target.id = {statement.Add(id)}" : string.Empty;
        statement.Where(
            $"""
            EXISTS (SELECT FROM platform.audit_targets AS target
              WHERE target.stream = entry.stream AND target.occurred_at = entry.occurred_at AND target.entry_id = entry.id
                AND target.type = {statement.Add(type)}{which})
            """
        );
    }

    /// <summary>
    /// Whoever is asked for, in each role. Each is read on its own, by its own index: one condition for both would be read by
    /// neither.
    /// </summary>
    private static IReadOnlyList<string> ActorOf(Statement statement, AuditLogFilter filter)
    {
        if (filter.ActorType is not { } type)
            return [];

        var kind = statement.Add(type);
        var which = filter.ActorId is { } id ? statement.Add(id) : null;
        string Is(string who) =>
            which is null ? $"entry.{who}_type = {kind}" : $"entry.{who}_type = {kind} AND entry.{who}_id = {which}";

        // Somebody may start what another of the same kind does: that entry is found once, by who did it.
        return [Is("actor"), $"{Is("initiator")} AND ({Is("actor")}) IS NOT TRUE"];
    }

    private static string NameOf<TEnum>(TEnum value)
        where TEnum : struct, Enum => Naming.SnakeCase(value.ToString());

    private static string StreamOf(AuditEntryKind kind) =>
        kind is AuditEntryKind.Change or AuditEntryKind.Read ? AuditEntry.ActivityStream : AuditEntry.AccessStream;

    private static TEnum Read<TEnum>(string stored)
        where TEnum : struct, Enum => Enum.Parse<TEnum>(stored, ignoreCase: true);

    private static List<AuditLogField> FieldsOf(string? json)
    {
        if (json is null)
            return [];

        using var document = JsonDocument.Parse(json);
        return
        [
            .. document
                .RootElement.EnumerateArray()
                .Select(field => new AuditLogField(
                    field.GetProperty("code").GetString()!,
                    field.TryGetProperty("part", out var part) ? part.GetString() : null,
                    field.TryGetProperty("hidden", out _),
                    field.TryGetProperty("before", out var before) ? ValueOf(before) : null,
                    field.TryGetProperty("after", out var after) ? ValueOf(after) : null
                )),
        ];
    }

    /// <summary>A value as it was written, without the JSON it was written in.</summary>
    private static object? ValueOf(JsonElement json) =>
        json.ValueKind switch
        {
            JsonValueKind.String => json.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when json.TryGetInt64(out var whole) => whole,
            JsonValueKind.Number when json.TryGetDecimal(out var exact) => exact,
            JsonValueKind.Number => json.GetDouble(),
            JsonValueKind.Array => json.EnumerateArray().Select(ValueOf).ToArray(),
            JsonValueKind.Object => json.EnumerateObject()
                .ToDictionary(one => one.Name, one => ValueOf(one.Value), StringComparer.Ordinal),
            _ => null,
        };

    private static async Task<ILookup<int, (AuditLogTarget Target, int Count)>> TargetsAsync(
        AuditRead read,
        List<Row> rows,
        (int Most, string? Type, string? Id) shown,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(SelectTargets, read.Connection, read.Transaction);
        command.Parameters.Add(new() { Value = rows.Select(row => row.Stream).ToArray() });
        command.Parameters.Add(new() { Value = rows.Select(row => row.At).ToArray() });
        command.Parameters.Add(new() { Value = rows.Select(row => row.Id).ToArray() });
        command.Parameters.Add(new() { Value = shown.Most });
        command.Parameters.Add(Text(shown.Type));
        command.Parameters.Add(Text(shown.Id));
        List<(int Place, AuditLogTarget Target, int Count)> targets = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            targets.Add(
                (
                    (int)reader.GetInt64(0) - 1,
                    new(
                        reader.GetString(1),
                        reader.GetString(2),
                        TextAt(reader, 3),
                        TextAt(reader, 4) is { } change ? Read<AuditTargetChange>(change) : null,
                        FieldsOf(TextAt(reader, 5))
                    ),
                    reader.GetInt32(6)
                )
            );
        }

        return targets.ToLookup(target => target.Place, target => (target.Target, target.Count));
    }

    private static NpgsqlParameter Text(string? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text };

    private static string? TextAt(NpgsqlDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : reader.GetString(column);

    private static ActorReference? InitiatorOf(Row row) =>
        row.InitiatorType is null ? null : new(row.InitiatorType, row.InitiatorId);

    private async Task<IReadOnlyList<AuditLogEntry>> ReadAsync(
        AuditRead read,
        Statement statement,
        string sql,
        (int Most, string? Type, string? Id) shown,
        CancellationToken cancellationToken
    )
    {
        List<Row> rows = [];
        await using (var command = statement.Command(sql, read))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                rows.Add(Row.Of(reader));
        }

        if (rows.Count == 0)
            return [];

        var targets = await TargetsAsync(read, rows, shown, cancellationToken);
        var names = await NamesAsync(read, rows, cancellationToken);
        return [.. rows.Select((row, place) => Compose(row, [.. targets[place]], names))];
    }

    private AuditLogEntry Compose(
        Row row,
        (AuditLogTarget Target, int Count)[] targets,
        Dictionary<(Guid Tenant, ActorReference Who), string?> names
    ) =>
        new()
        {
            Id = row.Id,
            OccurredAt = row.At,
            Kind = Read<AuditEntryKind>(row.Kind),
            Result = Read<AuditEntryResult>(row.Result),
            Action = row.Action,
            OperationId = row.OperationId,
            Actor = new(
                row.ActorType,
                row.ActorId,
                Unprotect(row.TenantId, AuditSchema.Entries, "actor_name", row.Id, row.ActorName)
            ),
            Initiator = InitiatorOf(row) is { } who
                ? new(who.Type, who.Id, names.GetValueOrDefault((row.TenantId ?? PersonalDataProtector.NoTenant, who)))
                : null,
            Device = Unprotect(row.TenantId, AuditSchema.Origins, "device", row.Id, row.Device),
            Address = Unprotect(row.TenantId, AuditSchema.Origins, "address", row.Id, row.Address),
            Reason = Unprotect(row.TenantId, AuditSchema.Entries, "reason", row.Id, row.Reason),
            Repeated = row.Repeated,
            Targets = [.. targets.Select(target => target.Target)],
            TargetCount = targets.Length == 0 ? 0 : targets[0].Count,
        };

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "One of two constants."
    )]
    private async Task<Dictionary<(Guid Tenant, ActorReference Who), string?>> NamesAsync(
        AuditRead read,
        List<Row> rows,
        CancellationToken cancellationToken
    )
    {
        Dictionary<(Guid Tenant, ActorReference Who), string?> names = [];
        var wanted = rows.Where(row => row.InitiatorId is not null)
            .GroupBy(row => row.TenantId ?? PersonalDataProtector.NoTenant, row => InitiatorOf(row)!);
        foreach (var tenant in wanted)
        {
            ActorReference[] who = [.. tenant.Distinct()];
            var isOfNone = tenant.Key == PersonalDataProtector.NoTenant;
            await using var command = new NpgsqlCommand(
                isOfNone ? SelectNamesOfNoTenant : SelectNames,
                read.Connection,
                read.Transaction
            );
            command.Parameters.Add(new() { Value = who.Select(one => one.Type).ToArray() });
            command.Parameters.Add(new() { Value = who.Select(one => one.Id!).ToArray() });
            if (!isOfNone)
                command.Parameters.Add(new() { Value = tenant.Key });

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                names[(tenant.Key, new(reader.GetString(0), reader.GetString(1)))] = Unprotect(
                    tenant.Key,
                    AuditSchema.Entries,
                    "actor_name",
                    reader.GetGuid(2),
                    reader.GetString(3)
                );
            }
        }

        return names;
    }

    /// <summary>
    /// The text of what is encrypted; <see langword="null"/> when there is none or no key of this host reads it. One value
    /// nobody can read hides itself and no other: the rest of the history is as good as before.
    /// </summary>
    private string? Unprotect(Guid? tenant, string table, string column, Guid entry, string? stored)
    {
        if (stored is null)
            return null;

        try
        {
            return protector.Unprotect(
                tenant ?? PersonalDataProtector.NoTenant,
                new($"{PlatformSchema.Name}.{table}", column, entry.ToString("D")),
                stored
            );
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            Log.Unreadable(logger, exception, column, entry);
            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The {Column} of the entry {Entry} of the audit could not be decrypted: it is shown as if it had none."
        )]
        public static partial void Unreadable(ILogger logger, Exception exception, string column, Guid entry);
    }

    /// <summary>A statement as it is built: what it asks for, and the values, which never become part of its text.</summary>
    private sealed class Statement
    {
        private readonly AuditReach _reach;
        private readonly List<string> _conditions = [];
        private readonly List<object> _values = [];

        public Statement(AuditReach reach)
        {
            _reach = reach;
            if (reach.IsAuditor)
                Where(
                    reach.Tenant is { } tenant ? $"entry.tenant_id = {Add(tenant.Value)}" : "entry.tenant_id IS NULL"
                );
        }

        public string Add(object value)
        {
            _values.Add(value);
            return $"${_values.Count}";
        }

        public void Where(string condition) => _conditions.Add(condition);

        public string Conditions(string? also = null)
        {
            IEnumerable<string> all = also is null ? _conditions : _conditions.Append(also);
            var text = new StringBuilder();
            foreach (var condition in all)
                text.Append(text.Length == 0 ? "\nWHERE " : "\n  AND ").Append(condition);

            return text.ToString();
        }

        /// <summary>
        /// The newest that meet every condition and one of the <paramref name="ways"/>. No entry may meet two.
        /// </summary>
        public string Newest(IReadOnlyList<string> ways, int take)
        {
            const string Order = "ORDER BY occurred_at DESC, id DESC LIMIT";
            string Of(string? way) =>
                $"SELECT {Columns}, {(_reach.IsAuditor ? Address : NoAddress)}\nFROM platform.audit_entries AS entry{Conditions(way)}\n{Order} {take}";
            return ways.Count == 0
                ? Of(way: null)
                : $"SELECT * FROM ({string.Join(" UNION ALL ", ways.Select(way => $"({Of(way)})"))}) AS either\n{Order} {take}";
        }

        [SuppressMessage(
            "Security",
            "CA2100:Review SQL queries for security vulnerabilities",
            Justification = "The text is put together from constants and the places of its parameters."
        )]
        public NpgsqlCommand Command(string sql, AuditRead read)
        {
            var command = new NpgsqlCommand(sql, read.Connection, read.Transaction);
            foreach (var value in _values)
                command.Parameters.Add(new() { Value = value });

            return command;
        }
    }

    /// <summary>An entry as its row has it.</summary>
    private sealed record Row(
        string Stream,
        DateTimeOffset At,
        Guid Id,
        string Kind,
        string Result,
        string Action,
        Guid OperationId,
        string ActorType,
        string? ActorId,
        string? ActorName,
        string? InitiatorType,
        string? InitiatorId,
        string? Reason,
        int Repeated,
        Guid? TenantId,
        string? Device,
        string? Address
    )
    {
        public static Row Of(NpgsqlDataReader reader) =>
            new(
                reader.GetString(0),
                reader.GetFieldValue<DateTimeOffset>(1),
                reader.GetGuid(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetGuid(6),
                reader.GetString(7),
                TextAt(reader, 8),
                TextAt(reader, 9),
                TextAt(reader, 10),
                TextAt(reader, 11),
                TextAt(reader, 12),
                reader.GetInt32(13),
                reader.IsDBNull(14) ? null : reader.GetGuid(14),
                TextAt(reader, 15),
                TextAt(reader, 16)
            );
    }
}
