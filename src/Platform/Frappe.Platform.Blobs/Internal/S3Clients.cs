using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Internal;

/// <summary>
/// The host's clients of the store: one that calls it and one that only signs, with the address clients use. The
/// SDK brings its own retries, so no other retry is put around it.
/// </summary>
internal sealed class S3Clients(IOptions<BlobOptions> options) : IDisposable
{
    private const int Retries = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly Lazy<AmazonS3Client> _store = new(() => Create(options.Value, options.Value.Endpoint!));
    private readonly Lazy<AmazonS3Client> _signer = new(() =>
        Create(options.Value, options.Value.PublicEndpoint ?? options.Value.Endpoint!)
    );

    public IAmazonS3 Store => _store.Value;

    public IAmazonS3 Signer => _signer.Value;

    public void Dispose()
    {
        if (_store.IsValueCreated)
            _store.Value.Dispose();

        if (_signer.IsValueCreated)
            _signer.Value.Dispose();
    }

    private static AmazonS3Client Create(BlobOptions options, Uri endpoint) =>
        new(
            new BasicAWSCredentials(options.AccessKey, options.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = endpoint.AbsoluteUri,
                AuthenticationRegion = options.Region,
                ForcePathStyle = true,
                MaxErrorRetry = Retries,
                Timeout = Timeout,
            }
        );
}
