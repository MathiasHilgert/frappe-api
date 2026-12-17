using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A dependency that never answers.</summary>
internal sealed class DownCheck : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(HealthCheckResult.Unhealthy("smtp.internal:25 refused the connection."));
}
