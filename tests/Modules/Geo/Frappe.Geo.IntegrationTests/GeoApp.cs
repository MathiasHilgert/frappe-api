using Frappe.Geo.Application.Ports;
using Frappe.Geo.Infrastructure;
using Frappe.Platform.Scheduling;
using TUnit.Core.Interfaces;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class GeoApp() : FrappeApp([new GeoModule()]), IAsyncInitializer
{
    /// <summary>The key of every test that runs the holiday job: it changes calendars the others read.</summary>
    public const string Holidays = "Holidays";

    internal MinistryServer Ministry { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public virtual Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Geo:Holidays:Official:BaseAddress"] = MinistryServer.Address;
        settings["Geo:Holidays:Official:Paths:AR"] = MinistryServer.Path;
        settings["Geo:Holidays:Official:Timeout"] = "00:00:02";
    }

    protected override void Configure(IServiceCollection services)
    {
        services
            .AddHttpClient(nameof(IOfficialHolidays))
            .ConfigurePrimaryHttpMessageHandler(() => new MinistryServer.Wire(Ministry));
        services.AddFrappeJobLauncher();
    }
}
