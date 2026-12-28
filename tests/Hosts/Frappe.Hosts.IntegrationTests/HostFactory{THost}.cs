using Frappe.Jobs;
using Frappe.Platform.Modules;
using Frappe.Widgets.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// Starts a real host from its own <c>Program</c>, pointed at the session's containers and composed with
/// <c>FrappeModules.All</c> plus Widgets, which never ships.
/// </summary>
internal sealed class HostFactory<THost>(
    HostsApp app,
    string environment = "Development",
    IReadOnlyDictionary<string, string?>? overrides = null,
    Action<IServiceCollection>? configure = null
) : WebApplicationFactory<THost>
    where THost : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        var settings = Settings();

        // A module reads some while it registers, before the factory adds its own: a real host has them all by then.
        foreach (var (name, value) in settings)
            builder.UseSetting(name, value);
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(settings));
        builder.ConfigureServices(
            (context, services) =>
            {
                services.AddModules(context.Configuration, [new WidgetsModule()]);
                app.AddFaultsTo(services);
                services
                    .AddHttpClient("ICalibrationGateway")
                    .ConfigurePrimaryHttpMessageHandler(() => new AnsweringProvider());
                configure?.Invoke(services);
            }
        );
    }

    private static bool IsOfTheSeals(string setting) => setting.StartsWith("Audit:Seals:", StringComparison.Ordinal);

    private Dictionary<string, string?> Settings()
    {
        Dictionary<string, string?> settings = new(app.Settings, StringComparer.Ordinal)
        {
            // Fast enough for a test to wait on, with the production shape.
            ["Messaging:PollInterval"] = "00:00:00.100",
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = string.Empty,
        };

        // Only the host that seals is told anything of the seals.
        if (!typeof(THost).Equals(typeof(JobsHost)))
        {
            foreach (var name in app.Settings.Keys.Where(IsOfTheSeals))
                settings.Remove(name);
        }

        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>(StringComparer.Ordinal))
            settings[name] = value;
        return settings;
    }
}
