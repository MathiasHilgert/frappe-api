using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A dependency that takes the question and never answers, whatever its client is told meanwhile.</summary>
internal sealed class SilentCheck : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) => new TaskCompletionSource<HealthCheckResult>().Task;
}
