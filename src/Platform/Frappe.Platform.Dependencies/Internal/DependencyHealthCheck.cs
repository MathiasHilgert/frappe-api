using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Dependencies.Internal;

/// <summary>
/// Runs an adapter's health check, remembers what it found and translates it by criticality: only a critical
/// dependency makes the host unhealthy.
/// </summary>
internal sealed class DependencyHealthCheck(
    DependencyRegistration registration,
    IHealthCheck inner,
    DependencyStatus status
) : IHealthCheck
{
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A health check that throws, for whatever reason, means the dependency is down."
    )]
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        bool available;
        try
        {
            // Not every client looks at the token, and a probe waits for the slowest check.
            var answer = await inner.CheckHealthAsync(context, cancellationToken).WaitAsync(cancellationToken);
            available = answer.Status == HealthStatus.Healthy;
        }
        catch (Exception)
        {
            available = false;
        }

        status.Record(registration.Name, available);
        if (available)
            return HealthCheckResult.Healthy();

        // The description is all a probe sees: a name and a criticality, never an address or an error message.
        return registration.Criticality switch
        {
            Criticality.Critical => HealthCheckResult.Unhealthy("critical dependency unavailable"),
            Criticality.Degradable => HealthCheckResult.Degraded("degradable dependency unavailable"),
            _ => HealthCheckResult.Healthy("optional dependency unavailable"),
        };
    }
}
