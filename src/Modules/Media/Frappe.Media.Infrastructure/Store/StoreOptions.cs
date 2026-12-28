using System.ComponentModel.DataAnnotations;

namespace Frappe.Media.Infrastructure.Store;

/// <summary>
/// The S3-compatible store of the pictures: SeaweedFS locally, any other in production. It is of this module alone, with an
/// address and keys of its own, and both buckets exist already.
/// </summary>
internal sealed class StoreOptions : IValidatableObject
{
    public const string Section = "Media:Store";

    /// <summary>The address the hosts reach the store at.</summary>
    [Required]
    public Uri? Endpoint { get; set; }

    /// <summary>The address people upload to, when it is another one.</summary>
    public Uri? PublicEndpoint { get; set; }

    /// <summary>The address the Worker reads and writes at, when it is another one.</summary>
    public Uri? WorkerEndpoint { get; set; }

    [Required]
    public string Region { get; set; } = "us-east-1";

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Where what is uploaded is kept, and what is made of it. Nobody reads it without a signature.</summary>
    [Required]
    public string PrivateBucket { get; set; } = string.Empty;

    /// <summary>Where the copies that everybody sees are.</summary>
    [Required]
    public string PublicBucket { get; set; } = string.Empty;

    /// <summary>The address anybody sees the public bucket at. It is written in mails: changing it breaks them.</summary>
    [Required]
    public Uri? PublicAddress { get; set; }

    /// <summary>How long somebody has to start an upload.</summary>
    [Range(typeof(TimeSpan), "00:00:30", "01:00:00")]
    public TimeSpan UploadLifetime { get; set; } = TimeSpan.FromMinutes(10);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.Equals(PrivateBucket, PublicBucket, StringComparison.Ordinal))
            yield return new(
                "The private bucket and the public one are two: anybody sees what is in the second.",
                [nameof(PrivateBucket), nameof(PublicBucket)]
            );

        (string Name, Uri? Address)[] addresses =
        [
            (nameof(Endpoint), Endpoint),
            (nameof(PublicEndpoint), PublicEndpoint),
            (nameof(WorkerEndpoint), WorkerEndpoint),
            (nameof(PublicAddress), PublicAddress),
        ];
        foreach (var (name, _) in addresses.Where(one => !SafeAddress.IsSafe(one.Address)))
            yield return new(SafeAddress.Rule, [name]);
    }
}
