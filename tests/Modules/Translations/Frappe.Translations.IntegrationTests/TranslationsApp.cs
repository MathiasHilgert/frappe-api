using Frappe.Platform.Scheduling;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Infrastructure;
using TUnit.Core.Interfaces;

namespace Frappe.Translations.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class TranslationsApp() : FrappeApp([new TranslationsModule()]), IAsyncInitializer
{
    internal DeepLServer DeepL { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Translations:DeepL:BaseAddress"] = DeepLServer.Address;
        settings["Translations:DeepL:ApiKey"] = DeepLServer.Key;
        settings["Translations:Quiet"] = "01:00:00";
        // The tests ask for more in a moment than an account may.
        settings["Translations:DeepL:Calls"] = "100000";
    }

    protected override void Configure(IServiceCollection services)
    {
        services
            .AddHttpClient(nameof(ITranslationProvider))
            .ConfigurePrimaryHttpMessageHandler(() => new DeepLServer.Wire(DeepL));
        services.AddFrappeJobLauncher();
    }
}
