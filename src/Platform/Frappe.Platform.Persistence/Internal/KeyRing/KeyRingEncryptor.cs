using System.Xml.Linq;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Frappe.Platform.Persistence.Internal.KeyRing;

/// <summary>Protects the secret of each new key before it is stored.</summary>
internal sealed class KeyRingEncryptor(PersonalDataProtector protector) : IXmlEncryptor
{
    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        ArgumentNullException.ThrowIfNull(plaintextElement);
        return new(KeyRingSecret.Protect(protector, plaintextElement), typeof(KeyRingDecryptor));
    }
}
