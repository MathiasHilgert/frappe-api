using System.Net;
using System.Text.Json;
using Frappe.Hosting.Defaults;
using Frappe.Platform.Dependencies;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What a dependency being down does to readiness depends on how critical it was declared.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class ReadinessTests(HostsApp app)
{
    private const string Database = "Persistence:ConnectionString";

    [Test]
    public async Task DegradableDependencyDown_KeepsTheHostReady_AndIsReportedAsDegraded()
    {
        var (status, body) = await ReadyAsync(Criticality.Degradable);

        await Assert.That(status).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(body.RootElement.GetProperty("status").GetString()).IsEqualTo("Degraded");
        await Assert.That(Dependency(body, "mail")).IsEqualTo("degradable dependency unavailable");
        await Assert.That(Dependency(body, "postgresql")).IsEqualTo("Healthy");
        body.Dispose();
    }

    [Test]
    public async Task OptionalDependencyDown_KeepsTheHostHealthy()
    {
        var (status, body) = await ReadyAsync(Criticality.Optional);

        await Assert.That(status).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(body.RootElement.GetProperty("status").GetString()).IsEqualTo("Healthy");
        await Assert.That(Dependency(body, "mail")).IsEqualTo("optional dependency unavailable");
        body.Dispose();
    }

    [Test]
    public async Task CriticalDependencyDown_TakesTheHostOutOfRotation_WithoutSayingWhy()
    {
        var (status, body) = await ReadyAsync(Criticality.Critical);

        await Assert.That(status).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(body.RootElement.GetProperty("status").GetString()).IsEqualTo("Unhealthy");
        await Assert.That(Dependency(body, "mail")).IsEqualTo("critical dependency unavailable");
        await Assert.That(body.RootElement.GetRawText()).DoesNotContain("smtp.internal");
        body.Dispose();
    }

    /// <summary>Everything the Api depends on is up but the dependency under test.</summary>
    private static bool IsReal(string setting) =>
        setting is Database
        || setting.StartsWith("Blobs:", StringComparison.Ordinal)
        || setting.StartsWith("Media:Store:", StringComparison.Ordinal);

    private static string? Dependency(JsonDocument body, string name) =>
        body.RootElement.GetProperty("dependencies").GetProperty(name).GetString();

    private async Task<(HttpStatusCode Status, JsonDocument Body)> ReadyAsync(Criticality criticality)
    {
        await using var api = await ApiEdge.StartAsync(
            configure: settings =>
            {
                foreach (var (name, value) in app.Settings.Where(setting => IsReal(setting.Key)))
                    settings[name] = value;
            },
            services: services => services.AddDependency<DownCheck>("mail", criticality)
        );

        using var response = await api.Client.GetAsync(new Uri(HealthPaths.Ready, UriKind.Relative));
        return (response.StatusCode, JsonDocument.Parse(await response.Content.ReadAsStringAsync()));
    }
}
