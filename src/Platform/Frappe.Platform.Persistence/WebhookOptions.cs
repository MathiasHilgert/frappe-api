using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>
/// The keys that protect stored webhook payloads. They are platform-level, not per tenant: the tenant of a
/// webhook is not known when it is stored. They are never the personal data keys.
/// </summary>
public sealed class WebhookOptions
{
    public const string Section = "Webhooks";

    /// <summary>The 256-bit encryption keys in Base64, by key id (for example <c>k1</c>).</summary>
    public IDictionary<string, string> Keys { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The id of the key new payloads are encrypted with. Older keys stay listed until their payloads are gone,
    /// and a new key reaches every host before it becomes the current one.</summary>
    [Required]
    public string CurrentKeyId { get; set; } = string.Empty;
}
