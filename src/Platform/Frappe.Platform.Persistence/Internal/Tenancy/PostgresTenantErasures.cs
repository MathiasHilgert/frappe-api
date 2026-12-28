using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Tenancy;

internal sealed partial class PostgresTenantErasures(
    UnitOfWorkConnection unitOfWork,
    NpgsqlDataSource dataSource,
    TenantParts parts,
    IAuditSeals seals,
    TimeProvider time,
    ILogger<PostgresTenantErasures> logger
) : ITenantErasures
{
    /// <summary>What answers. <c>$1</c> is the tenant, <c>$2</c> the part, <c>$3</c> now and <c>$4</c> <see cref="Again"/>.</summary>
    internal const string Answer = $"""
        UPDATE {Table} SET
          emptied_again_at = CASE WHEN emptied_at IS NOT NULL AND asked_at + $4 <= $3 THEN $3 END,
          emptied_at = coalesce(emptied_at, $3)
        WHERE tenant_id = $1 AND part = $2 AND emptied_again_at IS NULL
        """;

    /// <summary>
    /// How long after it was asked for each part does it again. What was repeated waits two days at most to be told in the
    /// audit, and is what arrives the latest.
    /// </summary>
    internal static readonly TimeSpan Again = TimeSpan.FromDays(3);

    private const int MostAtOnce = 100;

    private const string Table = $"{PlatformSchema.Name}.{PlatformSchema.TenantErasures}";

    private const string Ask = $"""
        INSERT INTO {Table} (tenant_id, part, asked_at, signature)
        SELECT $1, part, $3, $4 FROM unnest($2::text[]) AS part
        ON CONFLICT (tenant_id, part) DO UPDATE
        SET asked_at = excluded.asked_at, signature = excluded.signature, emptied_at = NULL, emptied_again_at = NULL
        """;

    private const string ListDue = $"""
        SELECT tenant_id, asked_at, signature FROM {Table}
        WHERE part = $1 AND emptied_again_at IS NULL AND (emptied_at IS NULL OR asked_at + $3 <= $2)
        ORDER BY asked_at, tenant_id
        """;

    private const string Find = $"""
        SELECT min(asked_at), coalesce(array_agg(part ORDER BY part) FILTER (WHERE emptied_at IS NULL), ARRAY[]::text[]),
          bool_and(emptied_again_at IS NOT NULL)
        FROM {Table} WHERE tenant_id = $1 HAVING count(*) > 0
        """;

    public async Task AskAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        if (unitOfWork.Transaction is null)
            throw new InvalidOperationException("A tenant is erased in a unit of work, with whatever says that it is.");

        await using var command = new NpgsqlCommand(Ask, unitOfWork.Connection, unitOfWork.Transaction);
        command.Parameters.Add(new() { Value = tenant.Value });
        command.Parameters.Add(new() { Value = parts.Names.ToArray() });
        var now = time.GetUtcNow();
        command.Parameters.Add(new() { Value = now });
        command.Parameters.Add(new() { Value = seals.SignErasure(tenant.Value, ActorReference.OfTenant(tenant), now) });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TenantId>> ListDueAsync(string part, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(ListDue);
        command.Parameters.Add(new() { Value = part });
        command.Parameters.Add(new() { Value = time.GetUtcNow() });
        command.Parameters.Add(new() { Value = Again });
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        List<TenantId> due = [];
        while (due.Count < MostAtOnce && await rows.ReadAsync(cancellationToken))
        {
            TenantId tenant = new(rows.GetGuid(0));
            var askedAt = await rows.GetFieldValueAsync<DateTimeOffset>(1, cancellationToken);
            var signature = rows.GetString(2);
            if (seals.IsErasureSigned(tenant.Value, ActorReference.OfTenant(tenant), askedAt, signature))
                due.Add(tenant);
            else
                Log.AskedByNobody(logger, tenant.Value, part);
        }

        return due;
    }

    public async Task AnswerAsync(TenantId tenant, string part, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = AnswerOf(tenant, part, time.GetUtcNow(), connection, transaction: null);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<TenantErasure?> FindAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Find);
        command.Parameters.Add(new() { Value = tenant.Value });
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        if (!await row.ReadAsync(cancellationToken))
            return null;

        return new(
            await row.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken),
            await row.GetFieldValueAsync<string[]>(1, cancellationToken),
            row.GetBoolean(2)
        );
    }

    internal static NpgsqlCommand AnswerOf(
        TenantId tenant,
        string part,
        DateTimeOffset now,
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction
    ) =>
        new(Answer, connection, transaction)
        {
            Parameters =
            {
                new() { Value = tenant.Value },
                new() { Value = part },
                new() { Value = now },
                new() { Value = Again },
            },
        };

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Critical,
            Message = "The database says that the tenant {TenantId} was erased, and nobody signed it, so {Part} was not emptied. Somebody wrote that row by hand."
        )]
        public static partial void AskedByNobody(ILogger logger, Guid tenantId, string part);
    }
}
