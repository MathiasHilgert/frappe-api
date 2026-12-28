using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Internal;

/// <summary>
/// The host's client of the store. The SDK brings its own retries, so no other retry is put around it.
/// </summary>
internal sealed class S3Clients(IOptions<BlobOptions> options) : IDisposable
{
    private const int Retries = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly Lazy<AmazonS3Client> _store = new(() => Create(options.Value));

    public IAmazonS3 Store => _store.Value;

    public void Dispose()
    {
        if (_store.IsValueCreated)
            _store.Value.Dispose();
    }

    private static AmazonS3Client Create(BlobOptions options) =>
        new(
            new BasicAWSCredentials(options.AccessKey, options.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = options.Endpoint!.AbsoluteUri,
                AuthenticationRegion = options.Region,
                ForcePathStyle = true,
                MaxErrorRetry = Retries,
                Timeout = Timeout,
            }
        );
}
