using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Tenancy;

/// <summary>
/// Empties the tables of each module of the tenants that were erased. A module goes whole or not at all, with its answer, and
/// one that cannot be emptied stops no other: it is said, and the next run finds it.
/// </summary>
[Schedule("0 7/10 * * * ?"), Global]
internal sealed partial class EmptyErasedTenantsJob(
    TenantParts parts,
    ITenantErasures erasures,
    NpgsqlDataSource dataSource,
    TimeProvider time,
    ILogger<EmptyErasedTenantsJob> logger
) : IJob
{
    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        var isWhole = true;
        foreach (var tables in parts.Tables)
        foreach (var tenant in await erasures.ListDueAsync(tables.Part, cancellationToken))
        {
            try
            {
                await EmptyAsync(tables, tenant, cancellationToken);
            }
            catch (NpgsqlException exception)
            {
                Log.NotEmptied(logger, exception, tables.Part, tenant.Value);
                isWhole = false;
            }
        }

        return isWhole ? Result.Success : PersistenceErrors.TenantNotEmptied;
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The statements are made of the tables of the model, quoted. The tenant is a parameter."
    )]
    private async Task EmptyAsync(TenantTables tables, TenantId tenant, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (
            var enter = new NpgsqlCommand("SELECT set_config('app.tenant_id', $1, true)", connection, transaction)
        )
        {
            enter.Parameters.Add(new() { Value = tenant.Value.ToString("D") });
            await enter.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var statement in tables.Statements)
        {
            // Years of a tenant, and nobody waits for an answer.
            await using var delete = new NpgsqlCommand(statement, connection, transaction) { CommandTimeout = 0 };
            delete.Parameters.Add(new() { Value = tenant.Value });
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var answer = PostgresTenantErasures.AnswerOf(
            tenant,
            tables.Part,
            time.GetUtcNow(),
            connection,
            transaction
        );
        await answer.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The tables of {Part} still keep something of the tenant {TenantId}, which was erased. The next run tries again."
        )]
        public static partial void NotEmptied(ILogger logger, Exception exception, string part, Guid tenantId);
    }
}
