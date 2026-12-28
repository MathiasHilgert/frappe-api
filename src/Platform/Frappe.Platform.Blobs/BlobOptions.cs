using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Blobs;

/// <summary>The S3-compatible store that holds the records of the platform: SeaweedFS locally, any other in production.</summary>
public sealed class BlobOptions
{
    public const string Section = "Blobs";

    /// <summary>The address the hosts reach the store at.</summary>
    [Required]
    public Uri? Endpoint { get; set; }

    /// <summary>The bucket whose answer says that the store is there. It exists already: the platform never creates it.</summary>
    [Required]
    public string Bucket { get; set; } = string.Empty;

    [Required]
    public string Region { get; set; } = "us-east-1";

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;
}
