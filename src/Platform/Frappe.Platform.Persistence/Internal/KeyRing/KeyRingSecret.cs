using System.Xml.Linq;
using Frappe.Platform.Persistence.Internal.Personal;

namespace Frappe.Platform.Persistence.Internal.KeyRing;

/// <summary>
/// The secret of a key of the ring as it is stored: protected with a master key of the platform, whose id it starts
/// with. Whoever reads the database, or a copy of it, cannot make a value the hosts would take as theirs.
/// </summary>
internal static class KeyRingSecret
{
    /// <summary>
    /// What tells these ciphertexts from every other one of no tenant. It is the same for the whole ring: a key is
    /// protected before anybody knows which row it gets.
    /// </summary>
    private static readonly PersonalLocation Location = new(
        $"{PlatformSchema.Name}.{PlatformSchema.DataProtectionKeys}",
        "xml",
        "secret"
    );

    public static XElement Protect(PersonalDataProtector protector, XElement secret) =>
        new(
            "platformSecret",
            protector.Protect(PersonalDataProtector.NoTenant, Location, secret.ToString(SaveOptions.DisableFormatting))
        );

    public static XElement Unprotect(PersonalDataProtector protector, XElement stored) =>
        XElement.Parse(protector.Unprotect(PersonalDataProtector.NoTenant, Location, stored.Value));

    /// <summary>Whether the key new values are protected with is the one of this secret.</summary>
    public static bool IsCurrent(PersonalDataProtector protector, XElement stored) =>
        stored.Value.StartsWith($"{protector.CurrentKeyId}:", StringComparison.Ordinal);
}
