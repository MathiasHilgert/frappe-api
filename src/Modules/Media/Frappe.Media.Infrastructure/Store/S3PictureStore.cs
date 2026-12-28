using System.Globalization;
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>Keeps the pictures of every business in two buckets, each under a folder of its own.</summary>
internal sealed partial class S3PictureStore(
    StoreClients clients,
    PictureKeys keys,
    IOptions<StoreOptions> options,
    TimeProvider time,
    ILogger<S3PictureStore> logger
) : IPictureStore
{
    private const string ContentType = "Content-Type";
    private const string ContentLength = "Content-Length";
    private const string IfNoneMatch = "If-None-Match";
    private const string Any = "*";

    /// <summary>One that is taken down stops being seen within the hour, wherever it was remembered.</summary>
    private const string Remembered = "public, max-age=3600";

    private readonly StoreOptions _options = options.Value;

    public async ValueTask<PictureUpload> SignUploadAsync(
        PictureId picture,
        PictureFormat format,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(format);
        cancellationToken.ThrowIfCancellationRequested();

        var expiresAt = time.GetUtcNow() + _options.UploadLifetime;
        var request = Signed.Request(clients.ForPeople, _options.PrivateBucket, HttpVerb.PUT, expiresAt);
        request.Key = keys.Original(picture);
        request.ContentType = format.Type.Value;
        request.Headers.ContentLength = format.Length.Value;
        request.Headers[IfNoneMatch] = Any;
        Dictionary<string, string> headers = new(StringComparer.Ordinal)
        {
            [ContentType] = format.Type.Value,
            [ContentLength] = format.Length.Value.ToString(CultureInfo.InvariantCulture),
            [IfNoneMatch] = Any,
        };
        return new(new Uri(await clients.ForPeople.GetPreSignedURLAsync(request)), headers, expiresAt);
    }

    public async Task<bool> ShowAsync(PictureId picture, CancellationToken cancellationToken) =>
        await CopyAsync(keys.Copy(picture, PictureKeys.Large), cancellationToken)
        && await CopyAsync(keys.Copy(picture, PictureKeys.Small), cancellationToken);

    public Task HideAllAsync(CancellationToken cancellationToken) =>
        DeleteAllAsync(_options.PublicBucket, keys.OfBusiness, cancellationToken);

    // What is private goes first: from then on nothing can be copied to where everybody sees it.
    public async Task DeleteAsync(PictureId picture, CancellationToken cancellationToken)
    {
        await DeleteAllAsync(_options.PrivateBucket, keys.Of(picture), cancellationToken);
        await DeleteAllAsync(_options.PublicBucket, keys.Of(picture), cancellationToken);
    }

    public async Task<bool> DeleteAllOfAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        try
        {
            await DeleteAllAsync(_options.PrivateBucket, PictureKeys.Of(tenant), cancellationToken);
            await DeleteAllAsync(_options.PublicBucket, PictureKeys.Of(tenant), cancellationToken);
            return true;
        }
#pragma warning disable CA1031 // Whatever stops it (the network, the time, a file that is locked) is of this business: the others go on.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Log.NotErased(logger, failure, tenant.Value);
            return false;
        }
    }

    private async Task<bool> CopyAsync(string key, CancellationToken cancellationToken)
    {
        CopyObjectRequest request = new()
        {
            SourceBucket = _options.PrivateBucket,
            SourceKey = key,
            DestinationBucket = _options.PublicBucket,
            DestinationKey = key,
            MetadataDirective = S3MetadataDirective.REPLACE,
            ContentType = "image/webp",
        };
        request.Headers.CacheControl = Remembered;
        try
        {
            await clients.Store.CopyObjectAsync(request, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    /// <summary>
    /// Deletes whatever starts with that. It asks for the first ones again and again until there are none: what is gone
    /// is not listed twice.
    /// </summary>
    private async Task DeleteAllAsync(string bucket, string prefix, CancellationToken cancellationToken)
    {
        while (true)
        {
            var found = await clients.Store.ListObjectsV2Async(
                new ListObjectsV2Request { BucketName = bucket, Prefix = prefix },
                cancellationToken
            );
            if (found.S3Objects is not { Count: > 0 } files)
                return;

            await clients.Store.DeleteObjectsAsync(
                new DeleteObjectsRequest
                {
                    BucketName = bucket,
                    Objects = files.ConvertAll(file => new KeyVersion { Key = file.Key }),
                    Quiet = true,
                },
                cancellationToken
            );
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            LogLevel.Error,
            "The store still keeps files of the business {TenantId}, which was erased. The next run tries again."
        )]
        public static partial void NotErased(ILogger logger, Exception exception, Guid tenantId);
    }
}
