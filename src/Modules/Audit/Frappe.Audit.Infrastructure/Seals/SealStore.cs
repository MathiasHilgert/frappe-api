using System.Globalization;
using System.Net;
using System.Text;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Frappe.Audit.Infrastructure.Seals;

/// <summary>
/// The S3-compatible store of the copies: SeaweedFS locally, any other in production. Each copy is a text that is written
/// once and never replaced. The SDK brings its own retries, so no other retry is put around it.
/// </summary>
internal sealed class SealStore(IOptions<SealCopyOptions> options) : IDisposable
{
    private const string Any = "*";
    private const int Attempts = 3;
    private const int Retries = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly Lazy<AmazonS3Client> _client = new(() => Create(options.Value));

    /// <summary>Keeps a text. Keeping the same one again does no harm, so whoever was interrupted repeats it.</summary>
    /// <returns>Whether it is there now; not when there is another one with that number.</returns>
    public async ValueTask<bool> KeepAsync(long run, string text, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _client.Value.PutObjectAsync(
                    new PutObjectRequest
                    {
                        BucketName = options.Value.Bucket,
                        Key = KeyOf(run),
                        ContentBody = text,
                        ContentType = "application/json; charset=utf-8",
                        IfNoneMatch = Any,
                    },
                    cancellationToken
                );
                return true;
            }
            catch (AmazonS3Exception exception)
                when (exception.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
            {
                // It is there: this one, whose answer was lost, or another.
                if (await ReadAsync(run, cancellationToken) is { } there)
                    return string.Equals(there, text, StringComparison.Ordinal);

                // Two asked at once, and the store gave it to neither.
                if (attempt == Attempts)
                    throw;
            }
        }
    }

    /// <summary>Reads one; <see langword="null"/> when there is none.</summary>
    public async ValueTask<string?> ReadAsync(long run, CancellationToken cancellationToken)
    {
        try
        {
            using var found = await _client.Value.GetObjectAsync(options.Value.Bucket, KeyOf(run), cancellationToken);
            using var reader = new StreamReader(found.ResponseStream, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Fails unless the store answers for the bucket with these credentials.</summary>
    public Task FindBucketAsync(CancellationToken cancellationToken) =>
        _client.Value.HeadBucketAsync(new HeadBucketRequest { BucketName = options.Value.Bucket }, cancellationToken);

    public void Dispose()
    {
        if (_client.IsValueCreated)
            _client.Value.Dispose();
    }

    private static string KeyOf(long run) =>
        string.Create(CultureInfo.InvariantCulture, $"platform/audit/seals/{run:D10}.json");

    private static AmazonS3Client Create(SealCopyOptions options) =>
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
