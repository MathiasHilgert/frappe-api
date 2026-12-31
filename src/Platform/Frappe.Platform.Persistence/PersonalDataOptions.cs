using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>
/// The master keys that protect personal data. They come from the secret store, are backed up separately from
/// the database and are never deleted while any value encrypted with them remains: key loss is data loss.
/// </summary>
public sealed class PersonalDataOptions
{
    public const string Section = "PersonalData";

    /// <summary>
    /// The 256-bit master encryption keys in Base64, by key id: letters from a to z, digits, <c>-</c>, <c>_</c> and
    /// <c>.</c>, as <c>k1</c>.
    /// </summary>
    public IDictionary<string, string> Keys { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The id of the key new values are encrypted with. Older keys stay listed so old values decrypt.</summary>
    [Required]
    public string CurrentKeyId { get; set; } = string.Empty;

    /// <summary>
    /// The 256-bit master key of exact-match lookups, in Base64. It is never an encryption key, and it never changes:
    /// the hashes it made are not made again, so with another one no value is found and none is unique any more.
    /// </summary>
    [Required]
    public string LookupKey { get; set; } = string.Empty;
}
