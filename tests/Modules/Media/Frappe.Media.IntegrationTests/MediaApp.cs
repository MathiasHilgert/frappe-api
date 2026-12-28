using Frappe.Media.Application.Ports;
using Frappe.Media.Infrastructure;
using Frappe.Platform.Scheduling;
using TUnit.Core.Interfaces;

namespace Frappe.Media.IntegrationTests;

/// <summary>The module on real PostgreSQL, NATS and store, started once per test session. Only who prepares is a stand-in.</summary>
public class MediaApp() : FrappeApp([new MediaModule()]), IAsyncInitializer
{
    internal PictureWorker Worker { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public Task InitializeAsync() => StartAsync();

    protected override void Configure(IServiceCollection services)
    {
        services.AddHttpClient(nameof(IPicturePreparer)).ConfigurePrimaryHttpMessageHandler(() => Worker.Connect());
        services.AddFrappeJobLauncher();
    }
}
