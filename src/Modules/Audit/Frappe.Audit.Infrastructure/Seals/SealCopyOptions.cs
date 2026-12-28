using System.ComponentModel.DataAnnotations;

namespace Frappe.Audit.Infrastructure.Seals;

/// <summary>
/// The store the copies of the seals are kept in. Only the Jobs host is told: no other seals, and no other should be able
/// to write there.
/// </summary>
internal sealed class SealCopyOptions : IValidatableObject
{
    public const string Section = "Audit:Seals";

    /// <summary>In the clear it goes only where nobody is on the way: this machine, or a name with no dots, which exists nowhere else.</summary>
    [Required]
    public Uri? Endpoint { get; set; }

    /// <summary>
    /// The bucket, which exists already. One of its own, where nothing can be changed or deleted for as long as the audit is
    /// kept, is what stops whoever has the credentials of the store.
    /// </summary>
    [Required]
    public string Bucket { get; set; } = string.Empty;

    [Required]
    public string Region { get; set; } = "us-east-1";

    [Required]
    public string AccessKey { get; set; } = string.Empty;

    [Required]
    public string SecretKey { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Endpoint is not null && !IsSafe(Endpoint))
            yield return new("The address must start with https://.", [nameof(Endpoint)]);
    }

    private static bool IsSafe(Uri address) =>
        address.IsAbsoluteUri
        && (
            string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || (
                string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                && (address.IsLoopback || !address.Host.Contains('.', StringComparison.Ordinal))
            )
        );
}
