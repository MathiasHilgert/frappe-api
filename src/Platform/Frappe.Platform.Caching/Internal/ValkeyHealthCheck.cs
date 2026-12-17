using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Caching.Internal;

/// <summary>Valkey answers a ping on the host's connection.</summary>
internal sealed class ValkeyHealthCheck(ValkeyConnection valkey) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var database = await valkey.DatabaseAsync();
        await database.PingAsync();
        return HealthCheckResult.Healthy();
    }
}
