using Amazon.S3;
using Amazon.S3.Model;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>What every signed address has. Whoever has one can use it, so none is ever logged.</summary>
internal static class Signed
{
    public static GetPreSignedUrlRequest Request(
        IAmazonS3 signer,
        string bucket,
        HttpVerb verb,
        DateTimeOffset expiresAt
    ) =>
        new()
        {
            BucketName = bucket,
            Verb = verb,
            Expires = expiresAt.UtcDateTime,
            Protocol = signer.Config.ServiceURL.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
                ? Protocol.HTTP
                : Protocol.HTTPS,
        };
}
