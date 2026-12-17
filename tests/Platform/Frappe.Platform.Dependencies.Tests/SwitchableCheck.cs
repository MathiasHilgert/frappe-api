using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Dependencies.Tests;

/// <summary>A dependency the test turns off and on, or makes throw.</summary>
internal sealed class SwitchableCheck : IHealthCheck
{
    public bool Up { get; set; } = true;

    public bool Throws { get; set; }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (Throws)
            throw new TimeoutException("Host=secret-host;Password=secret did not answer.");

        return Task.FromResult(
            Up ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Host=secret-host is down.")
        );
    }
}
