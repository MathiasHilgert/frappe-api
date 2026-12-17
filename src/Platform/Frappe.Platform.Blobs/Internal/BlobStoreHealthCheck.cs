using Amazon.S3.Model;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Internal;

/// <summary>The store answers for the bucket with this host's credentials.</summary>
internal sealed class BlobStoreHealthCheck(S3Clients clients, IOptions<BlobOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        await clients.Store.HeadBucketAsync(
            new HeadBucketRequest { BucketName = options.Value.Bucket },
            cancellationToken
        );
        return HealthCheckResult.Healthy();
    }
}
