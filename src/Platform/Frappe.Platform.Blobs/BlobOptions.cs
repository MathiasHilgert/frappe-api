using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Blobs;

/// <summary>The S3-compatible store that holds the files: SeaweedFS locally, any other in production.</summary>
public sealed class BlobOptions
{
    public const string Section = "Blobs";

    /// <summary>The address the hosts reach the store at.</summary>
    [Required]
    public Uri? Endpoint { get; set; }

    /// <summary>The address clients reach the store at, when it is another one. Signed addresses carry this one.</summary>
    public Uri? PublicEndpoint { get; set; }

    /// <summary>The bucket of every tenant's files. It exists already: the platform never creates it.</summary>
    [Required]
    public string Bucket { get; set; } = string.Empty;

    [Required]
    public string Region { get; set; } = "us-east-1";

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>How long a client has to start an upload.</summary>
    [Range(typeof(TimeSpan), "00:00:30", "01:00:00")]
    public TimeSpan UploadLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>How long a download address works. Whoever it is passed on to can use it that long.</summary>
    [Range(typeof(TimeSpan), "00:00:30", "01:00:00")]
    public TimeSpan DownloadLifetime { get; set; } = TimeSpan.FromMinutes(5);
}
