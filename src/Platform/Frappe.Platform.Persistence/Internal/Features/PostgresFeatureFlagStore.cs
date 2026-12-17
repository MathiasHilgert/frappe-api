using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Features;

/// <summary>
/// Reads a tenant's flags in the unit of work of the scope, or in a transaction of its own when none is open. A
/// handler already holds a connection: waiting for a second one could wait for other handlers that do the same.
/// </summary>
internal sealed class PostgresFeatureFlagStore(UnitOfWorkConnection unitOfWork, NpgsqlDataSource dataSource)
    : IFeatureFlagStore
{
    public async ValueTask<IReadOnlyList<string>> ListEnabledAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        if (unitOfWork.Transaction is { } open)
            return await ReadAsync(unitOfWork.Connection, open, tenant, cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (
            var scope = new NpgsqlCommand("SELECT set_config('app.tenant_id', $1, true)", connection, transaction)
        )
        {
            scope.Parameters.Add(new NpgsqlParameter { Value = tenant.ToString() });
            await scope.ExecuteNonQueryAsync(cancellationToken);
        }

        var names = await ReadAsync(connection, transaction, tenant, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return names;
    }

    private static async Task<List<string>> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            $"SELECT name FROM {PlatformSchema.Name}.{PlatformSchema.FeatureFlags} WHERE tenant_id = $1 AND enabled ORDER BY name",
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = tenant.Value });
        List<string> names = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            names.Add(reader.GetString(0));

        return names;
    }
}
