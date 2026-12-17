using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using NATS.NKeys;

namespace Frappe.Platform.Testing;

/// <summary>
/// What a test session's NATS server and its clients need to speak as production does: a certificate authority,
/// a server certificate it signed, and one NKey. Everything is generated per session and never written to the
/// repository.
/// </summary>
internal sealed class NatsCredentials
{
    private NatsCredentials(string authority, string certificate, string privateKey, string seed, string publicKey)
    {
        Authority = authority;
        Certificate = certificate;
        PrivateKey = privateKey;
        Seed = seed;
        PublicKey = publicKey;
    }

    public static string ConfigurationPath => "/etc/nats/frappe.conf";

    public static string CertificatePath => "/etc/nats/server.pem";

    public static string PrivateKeyPath => "/etc/nats/server-key.pem";

    /// <summary>The certificate authority, as PEM. Clients trust it.</summary>
    public string Authority { get; }

    /// <summary>The server's certificate, as PEM.</summary>
    public string Certificate { get; }

    /// <summary>The server's private key, as PEM.</summary>
    public string PrivateKey { get; }

    /// <summary>The seed of the host's NKey.</summary>
    public string Seed { get; }

    /// <summary>The public NKey the server authorizes.</summary>
    public string PublicKey { get; }

    /// <summary>The server configuration: JetStream, TLS for every client and the one authorized NKey.</summary>
    public string ServerConfiguration => $$"""
        jetstream {}
        tls {
          cert_file: "{{CertificatePath}}"
          key_file: "{{PrivateKeyPath}}"
        }
        authorization {
          users = [ { nkey: "{{PublicKey}}" } ]
        }
        """;

    public static NatsCredentials Generate()
    {
        var now = TimeProvider.System.GetUtcNow();
        using var authorityKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var authorityRequest = new CertificateRequest(
            "CN=Frappe test authority",
            authorityKey,
            HashAlgorithmName.SHA256
        );
        authorityRequest.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(certificateAuthority: true, false, 0, critical: true)
        );
        using var authority = authorityRequest.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(1));

        using var serverKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var serverRequest = new CertificateRequest("CN=localhost", serverKey, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        names.AddIpAddress(IPAddress.IPv6Loopback);
        serverRequest.CertificateExtensions.Add(names.Build());
        using var server = serverRequest.Create(
            authority,
            now.AddMinutes(-5),
            now.AddHours(23),
            RandomNumberGenerator.GetBytes(16)
        );

        using var key = KeyPair.CreatePair(PrefixByte.User);
        return new NatsCredentials(
            authority.ExportCertificatePem(),
            server.ExportCertificatePem(),
            serverKey.ExportPkcs8PrivateKeyPem(),
            key.GetSeed(),
            key.GetPublicKey()
        );
    }
}
