using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Tenancy;

internal sealed class PostgresTenantErasures(
    UnitOfWorkConnection unitOfWork,
    NpgsqlDataSource dataSource,
    TenantParts parts,
    TimeProvider time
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

    private const string Table = $"{PlatformSchema.Name}.{PlatformSchema.TenantErasures}";

    private const string Ask = $"""
        INSERT INTO {Table} (tenant_id, part, asked_at) SELECT $1, part, $3 FROM unnest($2::text[]) AS part
        ON CONFLICT (tenant_id, part) DO NOTHING
        """;

    private const string ListDue = $"""
        SELECT tenant_id FROM {Table}
        WHERE part = $1 AND emptied_again_at IS NULL AND (emptied_at IS NULL OR asked_at + $3 <= $2)
        ORDER BY asked_at, tenant_id LIMIT 100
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
        command.Parameters.Add(new() { Value = time.GetUtcNow() });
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
        while (await rows.ReadAsync(cancellationToken))
            due.Add(new(rows.GetGuid(0)));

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
}
