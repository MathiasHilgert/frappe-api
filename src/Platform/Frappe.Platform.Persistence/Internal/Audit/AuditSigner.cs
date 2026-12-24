using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Signs with ECDSA over P-256, so whoever checks a seal needs nothing that could make one:
/// <c>openssl dgst -sha256 -verify public.pem -signature seal.sig seal.json</c>.
/// </summary>
internal sealed class AuditSigner(IOptions<AuditSealOptions> options) : IDisposable
{
    private const int KeySize = 32;

    private readonly Lazy<ECDsa> _key = new(() => Import(options.Value.SigningKey));

    public string PublicKey => _key.Value.ExportSubjectPublicKeyInfoPem();

    public static bool IsKey(string base64)
    {
        try
        {
            using var key = Import(base64);
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or ArgumentException)
        {
            return false;
        }
    }

    public string Sign(string text) =>
        Convert.ToBase64String(
            _key.Value.SignData(
                Encoding.UTF8.GetBytes(text),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence
            )
        );

    public bool IsSigned(string text, string signature)
    {
        try
        {
            return _key.Value.VerifyData(
                Encoding.UTF8.GetBytes(text),
                Convert.FromBase64String(signature),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence
            );
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_key.IsValueCreated)
            _key.Value.Dispose();
    }

    private static ECDsa Import(string base64)
    {
        var secret = Convert.FromBase64String(base64);
        return secret.Length == KeySize
            ? ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = secret })
            : throw new FormatException("The key has another length.");
    }
}
