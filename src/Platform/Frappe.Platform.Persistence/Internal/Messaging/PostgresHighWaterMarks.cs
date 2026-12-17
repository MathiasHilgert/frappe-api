using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Messaging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Messaging;

internal sealed class PostgresHighWaterMarks(
    UnitOfWorkConnection unitOfWork,
    ICurrentPrincipal principal,
    TimeProvider time
) : IHighWaterMarks
{
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
    )]
    public async ValueTask<bool> TryAdvanceAsync(
        SubscriberDescriptor subscriber,
        string aggregateId,
        long version,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(subscriber);
        var table = Sql.Table(subscriber.Module, MessagingTables.Watermarks);

        // An equal version is processed: the update still matches, so one row is affected.
        await using var command = new NpgsqlCommand(
            $"""
            INSERT INTO {table} AS mark (consumer, aggregate_id, message_type, tenant_id, version, updated_at)
            VALUES ($1, $2, $3, $4, $5, $6)
            ON CONFLICT (consumer, aggregate_id, message_type) DO UPDATE
              SET version = EXCLUDED.version, updated_at = EXCLUDED.updated_at
              WHERE mark.version <= EXCLUDED.version
            """,
            unitOfWork.Connection,
            unitOfWork.Transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = subscriber.Consumer });
        command.Parameters.Add(new NpgsqlParameter { Value = aggregateId });
        command.Parameters.Add(new NpgsqlParameter { Value = subscriber.Message.Subject });
        command.Parameters.Add(Sql.Tenant(principal.TenantId));
        command.Parameters.Add(new NpgsqlParameter { Value = version });
        command.Parameters.Add(new NpgsqlParameter { Value = time.GetUtcNow() });
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
