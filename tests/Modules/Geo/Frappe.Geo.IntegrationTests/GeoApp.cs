using System.Globalization;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Infrastructure;
using Frappe.Geo.Infrastructure.Addresses.Georef;
using Frappe.Geo.Infrastructure.Addresses.Google;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.Logging;
using TUnit.Core.Interfaces;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class GeoApp() : FrappeApp([new GeoModule()]), IAsyncInitializer
{
    /// <summary>The key of every test that runs the holiday job: it changes calendars the others read.</summary>
    public const string Holidays = "Holidays";

    /// <summary>The key of every test that asks for addresses: they share the providers and the count of the day.</summary>
    public const string Addresses = "Addresses";

    internal MinistryServer Ministry { get; } = new();

    internal AddressServers AddressProviders { get; } = new();

    internal CapturedLogs Logs { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    /// <summary>The key Google is called with; none leaves Google out.</summary>
    protected virtual string? GoogleKey => AddressServers.Key;

    /// <summary>How many requests for addresses one origin may make in a minute.</summary>
    protected virtual int AddressRequestsPerMinute => 1_000_000;

    public virtual Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Geo:Holidays:Official:BaseAddress"] = MinistryServer.Address;
        settings["Geo:Holidays:Official:Paths:AR"] = MinistryServer.Path;
        settings["Geo:Holidays:Official:Timeout"] = "00:00:02";
        settings["Geo:Addresses:Providers:AR:0"] = "google";
        settings["Geo:Addresses:Providers:AR:1"] = "georef";
        settings["Geo:Addresses:Providers:ZZ:0"] = "georef";
        settings["Geo:Addresses:Google:BaseAddress"] = AddressServers.Google;
        settings["Geo:Addresses:Google:GeocodingAddress"] = AddressServers.Geocoding;
        settings["Geo:Addresses:Google:ApiKey"] = GoogleKey;
        settings["Geo:Addresses:Google:DailyCap"] = "5";
        settings["Geo:Addresses:Google:Timeout"] = "00:00:01";
        settings["Geo:Addresses:Georef:BaseAddress"] = AddressServers.Georef;
        settings["Api:MeteredRateLimit:PermitLimit"] = AddressRequestsPerMinute.ToString(CultureInfo.InvariantCulture);
    }

    protected override void Configure(IServiceCollection services)
    {
        services
            .AddHttpClient(nameof(IOfficialHolidays))
            .ConfigurePrimaryHttpMessageHandler(() => new MinistryServer.Wire(Ministry));
        foreach (var provider in new[] { nameof(IGoogleAddresses), nameof(IGeorefAddresses) })
            services
                .AddHttpClient(provider)
                .ConfigurePrimaryHttpMessageHandler(() => new AddressServers.Wire(AddressProviders));
        services.AddFrappeJobLauncher();
    }

    protected override void ConfigureApi(IServiceCollection services) =>
        services.AddLogging(logging => logging.AddProvider(Logs).AddFilter<CapturedLogs>(null, LogLevel.Trace));
}
