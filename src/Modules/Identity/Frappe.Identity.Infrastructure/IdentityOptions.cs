namespace Frappe.Identity.Infrastructure;

/// <summary>What the module is configured with.</summary>
internal sealed class IdentityOptions
{
    public const string Section = "Identity";

    /// <summary>
    /// The secret every code sent by mail is worked out with: 256 bits, in Base64. Whoever has it knows every code.
    /// Changing it spoils the codes that are on their way, which last 15 minutes.
    /// </summary>
    public string CodeKey { get; init; } = string.Empty;

    /// <summary>Where somebody writes when the address of their account changed and it was not them.</summary>
    public string Support { get; init; } = "soporte@frappe.la";
}
