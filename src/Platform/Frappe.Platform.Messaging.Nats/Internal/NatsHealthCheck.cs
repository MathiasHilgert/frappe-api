using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>The NATS server answers a ping on the host's connection.</summary>
internal sealed class NatsHealthCheck(NatsSession nats) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        await nats.Connection.PingAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
