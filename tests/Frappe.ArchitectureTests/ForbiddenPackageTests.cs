using System.Text.Json;
using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>
/// Packages that must never arrive, not even as someone else's dependency. Read from the lock files of everything
/// that ships, which list the whole graph.
/// </summary>
public sealed class ForbiddenPackageTests
{
    [Test]
    [Arguments(
        "mediators and buses",
        "MediatR.*|Mediator(\\..*)?|MassTransit.*|Wolverine.*|WolverineFx.*|Brighter.*|Paramore.*|NServiceBus.*|Rebus.*|SlimMessageBus.*"
    )]
    [Arguments(
        "libraries the platform replaces",
        "FluentValidation.*|AutoMapper.*|Riok\\.Mapperly.*|Mapster.*|Vogen.*|ErrorOr.*|FluentResults.*|Ardalis\\..*|FastEndpoints.*|Swashbuckle.*|NSwag.*|Hangfire.*|Serilog.*|NLog.*|Microsoft\\.AspNetCore\\.OData.*|Aspire\\..*"
    )]
    [Arguments(
        "identity providers, which only a scheme project may know",
        "Auth0.*|Okta.*|Duende.*|IdentityServer.*|OpenIddict.*|Clerk.*|WorkOS.*|Supabase.*|FirebaseAdmin.*|Keycloak.*|Microsoft\\.Identity.*|AWSSDK\\.CognitoIdentity.*|Microsoft\\.AspNetCore\\.Authentication\\..*"
    )]
    [Arguments(
        "vaults: secrets reach a host as configuration",
        "Azure\\.Security\\.KeyVault.*|Azure\\.Extensions\\.AspNetCore\\.Configuration\\.Secrets.*|AWSSDK\\.SecretsManager.*|AWSSDK\\.SimpleSystemsManagement.*|VaultSharp.*|Google\\.Cloud\\.SecretManager.*|Infisical.*|Doppler.*"
    )]
    public async Task ForbiddenPackage_IsInNoLockFileOfWhatShips(string what, string packages)
    {
        Regex forbidden = new(
            $@"\A({packages})\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(1)
        );
        var locks = Source.Files(Path.Combine(Source.Root, "src"), "packages.lock.json").ToList();

        var found = locks
            .SelectMany(file => Packages(file).Select(package => (File: file, Package: package)))
            .Where(entry => forbidden.IsMatch(entry.Package))
            .Select(entry => $"{Path.GetRelativePath(Source.Root, entry.File)}: {entry.Package}");

        await Assert.That(locks.Count).IsGreaterThan(20);
        await Assert.That(found.ToArray()).IsEmpty().Because($"it would bring {what}");
    }

    [Test]
    public async Task NoProject_TurnsOnUserSecrets()
    {
        // The generic host brings the package along; it reads nothing unless a project names its secrets.
        var projects = Source.Files(Source.Root, "*.*proj").Concat(Source.Files(Source.Root, "Directory.Build.*"));

        var named = projects.Where(file =>
            File.ReadAllText(file).Contains("<UserSecretsId", StringComparison.OrdinalIgnoreCase)
        );

        await Assert.That(named.ToArray()).IsEmpty();
    }

    private static List<string> Packages(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        return
        [
            .. document
                .RootElement.GetProperty("dependencies")
                .EnumerateObject()
                .SelectMany(framework => framework.Value.EnumerateObject())
                .Select(package => package.Name),
        ];
    }
}
