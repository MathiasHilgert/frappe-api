using System.ComponentModel.DataAnnotations;

namespace Frappe.Media.Infrastructure;

/// <summary>What whoever runs the platform may change of the module.</summary>
internal sealed class MediaOptions
{
    public const string Section = "Media";

    /// <summary>The biggest file somebody may upload. Cloudflare opens none over 20 MB.</summary>
    [Range(1, 20_000_000)]
    public long MaxBytes { get; set; } = 10_000_000;
}
