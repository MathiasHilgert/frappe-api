using System.Xml.Linq;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal.KeyRing;

/// <summary>
/// Reads what <see cref="KeyRingEncryptor"/> stored. Every stored key names this type, and Data Protection makes it from
/// that name with the services of the host: with another name or another constructor no host reads the ring.
/// </summary>
internal sealed class KeyRingDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);
        return KeyRingSecret.Unprotect(services.GetRequiredService<PersonalDataProtector>(), encryptedElement);
    }
}
