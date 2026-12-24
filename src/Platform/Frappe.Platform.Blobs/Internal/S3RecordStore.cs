using System.Net;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using Frappe.Platform.Application.Abstractions.Blobs;

namespace Frappe.Platform.Blobs.Internal;

/// <summary>Keeps the records of the platform under a prefix no tenant has.</summary>
internal sealed class S3RecordStore(S3Clients clients) : IRecordStore
{
    private const string Any = "*";
    private const int Attempts = 3;

    public async ValueTask<bool> KeepAsync(
        string bucket,
        BlobName name,
        string text,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await clients.Store.PutObjectAsync(
                    new PutObjectRequest
                    {
                        BucketName = bucket,
                        Key = KeyOf(name),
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
                if (await ReadAsync(bucket, name, cancellationToken) is { } there)
                    return string.Equals(there, text, StringComparison.Ordinal);

                // Two asked at once, and the store gave it to neither.
                if (attempt == Attempts)
                    throw;
            }
        }
    }

    public async ValueTask<string?> ReadAsync(string bucket, BlobName name, CancellationToken cancellationToken)
    {
        try
        {
            using var found = await clients.Store.GetObjectAsync(bucket, KeyOf(name), cancellationToken);
            using var reader = new StreamReader(found.ResponseStream, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private static string KeyOf(BlobName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return $"platform/{name.Value}";
    }
}
