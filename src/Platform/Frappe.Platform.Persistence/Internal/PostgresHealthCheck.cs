using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>PostgreSQL answers a query as the runtime role.</summary>
internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        await using var command = dataSource.CreateCommand("SELECT 1");
        await command.ExecuteScalarAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
