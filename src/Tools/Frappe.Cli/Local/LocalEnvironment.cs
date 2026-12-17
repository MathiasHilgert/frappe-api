using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using NATS.NKeys;

namespace Frappe.Cli.Local;

/// <summary>
/// The secrets of the local environment. Nothing here is versioned: <c>deploy/.env</c> is written from
/// <c>deploy/.env.example</c> with every <c>{{kind:name}}</c> replaced by a generated value, and NATS gets its
/// own certificate authority and one NKey per host, as in production.
/// </summary>
internal static partial class LocalEnvironment
{
    private const string Example = ".env.example";
    private const string Target = ".env";

    public static int Initialize(string root, bool force, TextWriter output)
    {
        var deploy = Path.Combine(root, "deploy");
        var nats = Path.Combine(deploy, "local", "nats");
        var target = Path.Combine(deploy, Target);
        var authorization = Path.Combine(nats, "auth.conf");
        if (!force && File.Exists(target) && File.Exists(authorization))
            return AddMissing(Path.Combine(deploy, Example), target, output);

        Directory.CreateDirectory(nats);
        WriteCertificates(nats);

        Dictionary<string, string> generated = new(StringComparer.Ordinal)
        {
            ["path:nats-ca"] = Path.Combine(nats, "ca.pem"),
        };
        List<string> publicKeys = [];
        var content = Placeholder()
            .Replace(File.ReadAllText(Path.Combine(deploy, Example)), match =>
            {
                var token = match.Groups["token"].Value;
                if (!generated.TryGetValue(token, out var value))
                {
                    value = Generate(token, publicKeys);
                    generated[token] = value;
                }

                return value;
            });
        File.WriteAllText(target, content);
        File.WriteAllText(authorization, Authorization(publicKeys));

        output.WriteLine($"Wrote {Path.GetRelativePath(root, target)} and {Path.GetRelativePath(root, nats)}.");
        return 0;
    }

    /// <summary>
    /// The example gains a variable when the platform gains a setting. An environment that already has its
    /// secrets keeps every one of them and gets only what it lacks, so pulling a change never loses local data.
    /// </summary>
    private static int AddMissing(string example, string target, TextWriter output)
    {
        var existing = File.ReadAllLines(target).Select(NameOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var exampleLines = File.ReadAllLines(example);
        var missing = exampleLines.Where(line => NameOf(line) is { } name && !existing.Contains(name)).ToList();
        if (missing.Count == 0)
        {
            output.WriteLine("The local environment already has its secrets. Pass --force to replace them.");
            return 0;
        }

        // A value shared with a variable that already exists is read back from it where the variable holds nothing
        // else. Where none does it cannot be generated again, and a new NATS seed changes the server's own
        // configuration: those need the whole environment replaced.
        var recovered = Recover(exampleLines, File.ReadAllLines(target));
        var known = exampleLines
            .Except(missing, StringComparer.Ordinal)
            .SelectMany(Tokens)
            .ToHashSet(StringComparer.Ordinal);
        var needed = missing.SelectMany(Tokens).Where(token => !recovered.ContainsKey(token)).ToList();
        if (
            needed.Exists(token =>
                known.Contains(token)
                || !(
                    token.StartsWith("key:", StringComparison.Ordinal)
                    || token.StartsWith("password:", StringComparison.Ordinal)
                )
            )
        )
        {
            output.WriteLine(
                $"deploy/{Target} lacks {string.Join(", ", missing.Select(NameOf))}, which cannot be added to the existing secrets. Run `just reset`: it replaces every secret and deletes the local data."
            );
            return 1;
        }

        Dictionary<string, string> generated = new(recovered, StringComparer.Ordinal);
        var added = missing.Select(line =>
            Placeholder()
                .Replace(line, match =>
                {
                    var token = match.Groups["token"].Value;
                    if (!generated.TryGetValue(token, out var value))
                    {
                        value = Generate(token, []);
                        generated[token] = value;
                    }

                    return value;
                })
        );
        File.AppendAllLines(
            target,
            [string.Empty, "# Added by `frappe local init` for settings newer than this file.", .. added]
        );
        output.WriteLine($"Added {string.Join(", ", missing.Select(NameOf))} to deploy/{Target}.");
        return 0;
    }

    /// <summary>The values behind the placeholders that are the whole value of a variable the environment has.</summary>
    private static Dictionary<string, string> Recover(string[] example, string[] target)
    {
        var values = target
            .Where(line => NameOf(line) is not null)
            .ToLookup(
                line => NameOf(line)!,
                line => line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..],
                StringComparer.Ordinal
            );
        Dictionary<string, string> recovered = new(StringComparer.Ordinal);
        foreach (var line in example)
        {
            if (NameOf(line) is not { } name || Placeholder().Match(line) is not { Success: true } match)
                continue;

            var isWhole = line.Length == name.Length + 1 + match.Length;
            if (isWhole && values[name].LastOrDefault() is { Length: > 0 } value)
                recovered[match.Groups["token"].Value] = value;
        }

        return recovered;
    }

    private static string? NameOf(string line)
    {
        var separator = line.IndexOf('=', StringComparison.Ordinal);
        return separator > 0 && !line.StartsWith('#', StringComparison.Ordinal) ? line[..separator] : null;
    }

    private static IEnumerable<string> Tokens(string line) =>
        Placeholder().Matches(line).Select(match => match.Groups["token"].Value);

    private static string Generate(string token, List<string> publicKeys)
    {
        var kind = token.Split(':')[0];
        switch (kind)
        {
            case "password":
                return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
            case "key":
                return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            case "seed":
                using (var pair = KeyPair.CreatePair(PrefixByte.User))
                {
                    publicKeys.Add(pair.GetPublicKey());
                    return pair.GetSeed();
                }

            default:
                throw new InvalidOperationException(
                    $"deploy/{Example} holds the unknown placeholder '{{{{{token}}}}}'."
                );
        }
    }

    /// <summary>Every host's public NKey: the server lets in nobody else.</summary>
    private static string Authorization(List<string> publicKeys)
    {
        var users = new StringBuilder();
        foreach (var key in publicKeys)
            users.Append(CultureInfo.InvariantCulture, $"    {{ nkey: \"{key}\" }}\n");

        return $"authorization {{\n  users = [\n{users}  ]\n}}\n";
    }

    private static void WriteCertificates(string folder)
    {
        var now = TimeProvider.System.GetUtcNow();
        using var authorityKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var authorityRequest = new CertificateRequest(
            "CN=Frappe local authority",
            authorityKey,
            HashAlgorithmName.SHA256
        );
        authorityRequest.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(certificateAuthority: true, false, 0, critical: true)
        );
        using var authority = authorityRequest.CreateSelfSigned(now.AddDays(-1), now.AddYears(5));

        using var serverKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var serverRequest = new CertificateRequest("CN=nats", serverKey, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("nats");
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        names.AddIpAddress(IPAddress.IPv6Loopback);
        serverRequest.CertificateExtensions.Add(names.Build());
        using var server = serverRequest.Create(
            authority,
            now.AddDays(-1),
            now.AddYears(2),
            RandomNumberGenerator.GetBytes(16)
        );

        File.WriteAllText(Path.Combine(folder, "ca.pem"), authority.ExportCertificatePem());
        File.WriteAllText(Path.Combine(folder, "server.pem"), server.ExportCertificatePem());
        File.WriteAllText(Path.Combine(folder, "server-key.pem"), serverKey.ExportPkcs8PrivateKeyPem());
    }

    [GeneratedRegex(
        @"\{\{(?<token>[a-z]+:[a-z0-9-]+)\}\}",
        RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Placeholder();
}
