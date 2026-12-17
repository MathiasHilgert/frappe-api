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
        builder.ConfigureAppConfiguration(configuration =>
        {
            configuration.AddInMemoryCollection(app.Settings);

            // Fast enough for a test to wait on, with the production shape.
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Messaging:PollInterval"] = "00:00:00.100",
                    ["OTEL_EXPORTER_OTLP_ENDPOINT"] = string.Empty,
                }
            );
            if (overrides is not null)
                configuration.AddInMemoryCollection(overrides);
        });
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
}
