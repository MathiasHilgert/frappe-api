using System.Globalization;
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Blobs;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs.Internal;

/// <summary>Keeps the blobs of every tenant in one bucket, each under its tenant's prefix.</summary>
internal sealed class S3BlobStore(
    S3Clients clients,
    ICurrentPrincipal principal,
    IOptions<BlobOptions> options,
    TimeProvider time
) : IBlobStore
{
    private const string ContentType = "Content-Type";
    private const string ContentLength = "Content-Length";
    private const string IfNoneMatch = "If-None-Match";
    private const string Any = "*";

    private readonly BlobOptions _options = options.Value;

    public async ValueTask<PresignedUpload> CreateUploadAsync(
        BlobName name,
        string contentType,
        long length,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        cancellationToken.ThrowIfCancellationRequested();

        var expiresAt = time.GetUtcNow() + _options.UploadLifetime;
        var request = Presigned(name, HttpVerb.PUT, expiresAt);
        request.ContentType = contentType;
        request.Headers.ContentLength = length;
        request.Headers[IfNoneMatch] = Any;
        Dictionary<string, string> headers = new(StringComparer.Ordinal)
        {
            [ContentType] = contentType,
            [ContentLength] = length.ToString(CultureInfo.InvariantCulture),
            [IfNoneMatch] = Any,
        };
        return new(new Uri(await clients.Signer.GetPreSignedURLAsync(request)), headers, expiresAt);
    }

    public async ValueTask<PresignedDownload> CreateDownloadAsync(BlobName name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expiresAt = time.GetUtcNow() + _options.DownloadLifetime;
        var request = Presigned(name, HttpVerb.GET, expiresAt);
        request.ResponseHeaderOverrides.ContentDisposition = "attachment";
        return new(new Uri(await clients.Signer.GetPreSignedURLAsync(request)), expiresAt);
    }

    public async ValueTask<BlobInfo?> FindAsync(BlobName name, CancellationToken cancellationToken)
    {
        try
        {
            var found = await clients.Store.GetObjectMetadataAsync(_options.Bucket, KeyOf(name), cancellationToken);
            return new(found.ContentLength, found.Headers.ContentType);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async ValueTask DeleteAsync(BlobName name, CancellationToken cancellationToken) =>
        await clients.Store.DeleteObjectAsync(_options.Bucket, KeyOf(name), cancellationToken);

    private GetPreSignedUrlRequest Presigned(BlobName name, HttpVerb verb, DateTimeOffset expiresAt) =>
        new()
        {
            BucketName = _options.Bucket,
            Key = KeyOf(name),
            Verb = verb,
            Expires = expiresAt.UtcDateTime,
            Protocol = clients.Signer.Config.ServiceURL.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
                ? Protocol.HTTP
                : Protocol.HTTPS,
        };

    private string KeyOf(BlobName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var tenant = principal.TenantId
            ?? throw new InvalidOperationException("Work that belongs to no tenant has no blobs.");
        return $"tenants/{tenant}/{name.Value}";
    }
}
