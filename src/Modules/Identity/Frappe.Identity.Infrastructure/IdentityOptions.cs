using System.ComponentModel.DataAnnotations;

namespace Frappe.Identity.Infrastructure;

/// <summary>What the module is configured with.</summary>
internal sealed class IdentityOptions
{
    public const string Section = "Identity";

    /// <summary>
    /// The secret every code sent by mail is worked out with: 256 bits, in Base64. Whoever has it knows every code.
    /// Changing it spoils the codes that are on their way, which last 15 minutes.
    /// </summary>
    [Required, Base64String, StringLength(44, MinimumLength = 44)]
    public string CodeKey { get; init; } = string.Empty;

    /// <summary>The address of the console, ending in a slash: where the buttons of the mails go.</summary>
    [Required]
    public Uri? Console { get; init; }
}
