using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Audit.Infrastructure.Seals;

/// <summary>The store answers for the bucket with this host's credentials.</summary>
internal sealed class SealStoreHealthCheck(SealStore store) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        await store.FindBucketAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
