using Frappe.Media.Application.Ports;
using Frappe.Media.Infrastructure;
using Frappe.Media.Infrastructure.Store;
using Frappe.Media.IntegrationTests.Store;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TUnit.Core.Interfaces;

namespace Frappe.Media.IntegrationTests;

/// <summary>The module on real PostgreSQL, NATS and store, started once per test session. Only who prepares is a stand-in.</summary>
public class MediaApp() : FrappeApp([new MediaModule()]), IAsyncInitializer
{
    internal PictureWorker Worker { get; } = new();

    internal WatchedStore.Moments Moments { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public Task InitializeAsync() => StartAsync();

    protected override void Configure(IServiceCollection services)
    {
        services.AddHttpClient(nameof(IPicturePreparer)).ConfigurePrimaryHttpMessageHandler(() => Worker.Connect());
        services.AddSingleton(Moments);
        services.AddScoped<S3PictureStore>();
        services.Replace(ServiceDescriptor.Scoped<IPictureStore, WatchedStore>());
        services.AddFrappeJobLauncher();
    }
}
