using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>The inbox of the consuming module, read and written on the connection of the unit of work.</summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal sealed class PostgresInbox(
    UnitOfWorkConnection unitOfWork,
    NpgsqlDataSource dataSource,
    ICurrentPrincipal principal,
    TimeProvider time
) : IInbox
{
    public async ValueTask<bool> IsProcessedAsync(InboxKey key, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            $"SELECT EXISTS (SELECT 1 FROM {Table(key)} WHERE consumer = $1 AND message_id = $2)",
            unitOfWork.Connection,
            unitOfWork.Transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = key.Consumer });
        command.Parameters.Add(new NpgsqlParameter { Value = key.MessageId });
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async ValueTask<bool> RecordAsync(InboxKey key, CancellationToken cancellationToken)
    {
        await using var command = Insert(key, unitOfWork.Connection, unitOfWork.Transaction);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async ValueTask RecordSeparatelyAsync(InboxKey key, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = Insert(key, connection, transaction: null);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Table(InboxKey key) => Sql.Table(key.Module, MessagingTables.Inbox);

    /// <summary>A delivery that lost the race waits for the winner to commit and then inserts nothing.</summary>
    private NpgsqlCommand Insert(InboxKey key, NpgsqlConnection connection, NpgsqlTransaction? transaction)
    {
        var command = new NpgsqlCommand(
            $"""
            INSERT INTO {Table(key)} (consumer, message_id, tenant_id, processed_at) VALUES ($1, $2, $3, $4)
            ON CONFLICT (consumer, message_id) DO NOTHING
            """,
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = key.Consumer });
        command.Parameters.Add(new NpgsqlParameter { Value = key.MessageId });
        command.Parameters.Add(Sql.Tenant(principal.TenantId));
        command.Parameters.Add(new NpgsqlParameter { Value = time.GetUtcNow() });
        return command;
    }
}
