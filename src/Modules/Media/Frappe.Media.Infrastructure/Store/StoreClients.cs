using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>
/// The host's clients of the store: one that calls it, and two that only sign, each with the address whoever uses the
/// signature knows it by. The SDK brings its own retries, so no other retry is put around it.
/// </summary>
internal sealed class StoreClients(IOptions<StoreOptions> options) : IDisposable
{
    private const int Retries = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly Lazy<AmazonS3Client> _store = new(() => Create(options.Value, address: null));
    private readonly Lazy<AmazonS3Client> _forPeople = new(() => Create(options.Value, options.Value.PublicEndpoint));
    private readonly Lazy<AmazonS3Client> _forWorker = new(() => Create(options.Value, options.Value.WorkerEndpoint));

    public IAmazonS3 Store => _store.Value;

    public IAmazonS3 ForPeople => _forPeople.Value;

    public IAmazonS3 ForWorker => _forWorker.Value;

    public void Dispose()
    {
        foreach (var client in new[] { _store, _forPeople, _forWorker }.Where(client => client.IsValueCreated))
            client.Value.Dispose();
    }

    private static AmazonS3Client Create(StoreOptions options, Uri? address) =>
        new(
            new BasicAWSCredentials(options.AccessKey, options.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = (address ?? options.Endpoint!).AbsoluteUri,
                AuthenticationRegion = options.Region,
                ForcePathStyle = true,
                MaxErrorRetry = Retries,
                Timeout = Timeout,
            }
        );
}
