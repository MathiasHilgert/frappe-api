using System.Globalization;
using Frappe.Branches.Infrastructure;
using Frappe.Businesses.Contracts;
using Frappe.Geo.Infrastructure;
using Frappe.Identity.Contracts;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Frappe.Translations.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Core.Interfaces;

namespace Frappe.Branches.IntegrationTests;

/// <summary>
/// The module on real PostgreSQL and NATS, started once per test session, next to the real catalogue of Geo. What the module
/// Businesses says is of a stand-in, so a test decides whether a business works and how it is reached.
/// </summary>
public class BranchesApp()
    : FrappeApp([new BranchesModule(), new GeoModule(), new TranslationsModule()]),
        IAsyncInitializer
{
    private static readonly string[] Languages = ["de", "en", "es", "es-AR", "fr", "it", "pt", "pt-BR"];

    internal KnownBusinesses Businesses { get; } = new();

    /// <summary>Who has an account.</summary>
    internal KnownPeople People { get; } = new();

    /// <summary>The provider that translates.</summary>
    internal TranslatorServer Translator { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public virtual Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var (index, language) in Languages.Index())
            settings[string.Create(CultureInfo.InvariantCulture, $"Localization:Content:{index}")] = language;

        // Nobody asks Geo for an address nor for the holidays of a government here: only for what its files say.
        settings["Geo:Holidays:Official:BaseAddress"] = "https://government.test/";
        settings["Geo:Addresses:Google:BaseAddress"] = "https://places.test/";
        settings["Geo:Addresses:Google:GeocodingAddress"] = "https://geocoding.test/";
        settings["Geo:Addresses:Georef:BaseAddress"] = "https://georef.test/";
        settings["Console:Address"] = "https://console.test/";
        settings["Translations:DeepL:BaseAddress"] = "https://translator.test/";
        settings["Translations:DeepL:ApiKey"] = "translator-key";
        settings["Translations:DeepL:Calls"] = "100000";
        // Nothing is translated on its own: a text would change while a test looks at it.
        settings["Translations:Quiet"] = "01:00:00";
    }

    protected override void Configure(IServiceCollection services)
    {
        services.AddFrappeJobLauncher();
        services.AddSingleton(Businesses);
        services.AddScoped<IBusinessesFacade, KnownBusinesses.Facade>();
        services.AddSingleton<IIdentityFacade>(People);
        services.AddHttpClient("ITranslationProvider").ConfigurePrimaryHttpMessageHandler(() => Translator.Connect());
    }
}
