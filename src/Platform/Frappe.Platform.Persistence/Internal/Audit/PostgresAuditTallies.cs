using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

internal sealed class PostgresAuditTallies(NpgsqlDataSource dataSource) : IAuditTallies
{
    private const string IsOpen =
        $"SELECT EXISTS (SELECT FROM {PlatformSchema.Name}.{PlatformSchema.AuditTallies} WHERE id = $1)";

    private const string Drop = $"DELETE FROM {PlatformSchema.Name}.{PlatformSchema.AuditTallies} WHERE id = $1";

    private const string Open = $"""
        INSERT INTO {PlatformSchema.Name}.{PlatformSchema.AuditTallies} (id, kind, note, due_at)
        VALUES ($1, $2, $3, $4) ON CONFLICT DO NOTHING
        """;

    private const string Rewrite =
        $"UPDATE {PlatformSchema.Name}.{PlatformSchema.AuditTallies} SET note = $3 WHERE id = $1 AND note = $2";

    private const string ListDue = $"""
        SELECT id, kind, note, due_at FROM {PlatformSchema.Name}.{PlatformSchema.AuditTallies}
        WHERE due_at <= $1 AND (due_at, id) > ($2, $3) ORDER BY due_at, id LIMIT $4
        """;

    public async Task<bool> IsOpenAsync(string id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(IsOpen);
        command.Parameters.Add(new() { Value = id });
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    public async Task OpenAsync(AuditTally tally, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Open);
        command.Parameters.Add(new() { Value = tally.Id });
        command.Parameters.Add(new() { Value = tally.Kind });
        command.Parameters.Add(new() { Value = tally.Note });
        command.Parameters.Add(new() { Value = tally.DueAt });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditTally>> ListDueAsync(
        DateTimeOffset now,
        AuditTally? after,
        int limit,
        CancellationToken cancellationToken
    )
    {
        await using var command = dataSource.CreateCommand(ListDue);
        command.Parameters.Add(new() { Value = now });
        command.Parameters.Add(new() { Value = after?.DueAt ?? DateTimeOffset.MinValue });
        command.Parameters.Add(new() { Value = after?.Id ?? string.Empty });
        command.Parameters.Add(new() { Value = limit });
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        List<AuditTally> due = [];
        while (await row.ReadAsync(cancellationToken))
        {
            due.Add(
                new(
                    row.GetString(0),
                    row.GetString(1),
                    row.GetString(2),
                    await row.GetFieldValueAsync<DateTimeOffset>(3, cancellationToken)
                )
            );
        }

        return due;
    }

    public async Task RewriteAsync(AuditTally tally, string note, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Rewrite);
        command.Parameters.Add(new() { Value = tally.Id });
        command.Parameters.Add(new() { Value = tally.Note });
        command.Parameters.Add(new() { Value = note });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DropAsync(string id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Drop);
        command.Parameters.Add(new() { Value = id });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
