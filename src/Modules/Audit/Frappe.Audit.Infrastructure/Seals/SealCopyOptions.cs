using System.ComponentModel.DataAnnotations;

namespace Frappe.Audit.Infrastructure.Seals;

/// <summary>Where the copies of the seals are kept.</summary>
internal sealed class SealCopyOptions
{
    public const string Section = "Audit:Seals";

    /// <summary>
    /// The bucket, which exists already. One of its own, where nothing can be changed or deleted for as long as the audit is
    /// kept, is what stops whoever has the credentials of the store.
    /// </summary>
    [Required]
    public string Bucket { get; set; } = string.Empty;
}
