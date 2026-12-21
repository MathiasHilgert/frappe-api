using Frappe.Platform.Testing;
using Frappe.Widgets.Infrastructure;
using TUnit.Core.Interfaces;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// PostgreSQL and NATS for the real hosts, migrated with Widgets. This fixture runs no relay and no consumer of
/// its own: whatever happens to a message here, a host did it.
/// </summary>
public sealed class HostsApp() : FrappeApp([new WidgetsModule()]), IAsyncInitializer
{
    /// <summary>
    /// The key of every test that starts a Worker. Workers share the durable consumers, as replicas do, so a test
    /// that reasons about which Worker holds a message cannot overlap another Worker.
    /// </summary>
    public const string WorkerKey = "Worker";

    protected override bool RunsMessaging => false;

    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Widgets:Acme:WebhookSecret"] = "acme-signing-secret";
        settings["Widgets:Calibrator:BaseAddress"] = "https://calibrator.test/";
        settings["Widgets:Calibrator:ApiKey"] = "calibrator-key";
        settings["Geo:Holidays:Official:BaseAddress"] = "https://ministry.test/";
        settings["Geo:Addresses:Google:BaseAddress"] = "https://google.test/";
        settings["Geo:Addresses:Google:GeocodingAddress"] = "https://geocoding.test/";
        settings["Geo:Addresses:Georef:BaseAddress"] = "https://georef.test/api/";
        settings["Identity:CodeKey"] = Convert.ToBase64String(new byte[32]);
        settings["Identity:Console"] = "https://console.test/";
        settings["Identity:LeakedPasswords:BaseAddress"] = "https://leaks.test/";
    }
}
