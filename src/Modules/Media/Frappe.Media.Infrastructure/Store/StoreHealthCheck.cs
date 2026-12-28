using Amazon.S3.Model;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>The store answers for both buckets with the keys of this host.</summary>
internal sealed class StoreHealthCheck(StoreClients clients, IOptions<StoreOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var bucket in new[] { options.Value.PrivateBucket, options.Value.PublicBucket })
        {
            await clients.Store.HeadBucketAsync(new HeadBucketRequest { BucketName = bucket }, cancellationToken);
        }

        return HealthCheckResult.Healthy();
    }
}
