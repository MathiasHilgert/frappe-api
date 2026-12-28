namespace Frappe.Businesses.Infrastructure;

/// <summary>What the module is configured with.</summary>
internal sealed class BusinessesOptions
{
    public const string Section = "Businesses";

    /// <summary>
    /// The secret the links of the invitations are made with: 256 bits, in Base64. Whoever has it makes a link of any
    /// invitation. Changing it spoils the ones that are waiting, which are sent again.
    /// </summary>
    public string InvitationKey { get; init; } = string.Empty;
}
