using System.Globalization;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Infrastructure;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Identity.Contracts;
using Frappe.Media.Infrastructure;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Frappe.Translations.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TUnit.Core.Interfaces;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>
/// The module on real PostgreSQL and NATS, started once per test session. The tenants are the businesses the tests create,
/// and who enters one is decided by the module: the stand-ins of the other fixtures are out of the way.
/// </summary>
public class BusinessesApp()
    : FrappeApp([new BusinessesModule(), new TranslationsModule(), new MediaModule()]),
        IAsyncInitializer
{
    public static IReadOnlyList<string> Languages { get; } = ["de", "en", "es", "es-AR", "fr", "it", "pt", "pt-BR"];

    /// <summary>The provider that translates.</summary>
    internal TranslatorServer Translator { get; } = new();

    /// <summary>Who prepares the logos.</summary>
    internal PictureWorker Pictures { get; } = new();

    /// <summary>Who has an account. Whoever only has an id has none that can be read.</summary>
    internal KnownPeople People { get; } = new();

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public virtual Task InitializeAsync() => StartAsync();

    /// <summary>The languages of the hosts, so somebody from Argentina reads what is written for them.</summary>
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var (index, language) in Languages.Index())
            settings[string.Create(CultureInfo.InvariantCulture, $"Localization:Content:{index}")] = language;

        settings["Businesses:InvitationKey"] = Convert.ToBase64String([
            .. Enumerable.Range(1, 32).Select(one => (byte)one),
        ]);
        settings["Console:Address"] = "https://console.test/";
        settings["Api:StrictRateLimit:PermitLimit"] = "1000000";
        settings["Api:MailRateLimit:PermitLimit"] = "1000000";
        settings["Translations:DeepL:BaseAddress"] = "https://translator.test/";
        settings["Translations:DeepL:ApiKey"] = "translator-key";
        settings["Translations:DeepL:Calls"] = "100000";
        // Nothing is translated on its own: a text would change while a test looks at it.
        settings["Translations:Quiet"] = "01:00:00";
    }

    protected override void Configure(IServiceCollection services)
    {
        services.AddFrappeJobLauncher();
        services.AddHttpClient("ITranslationProvider").ConfigurePrimaryHttpMessageHandler(() => Translator.Connect());
        services.AddHttpClient("IPicturePreparer").ConfigurePrimaryHttpMessageHandler(() => Pictures.Connect());
        services.AddSingleton<IIdentityFacade>(People);
        services.Replace(ServiceDescriptor.Scoped<IInvitationAllowance, PatientAllowance>());
        services.RemoveAll<ITenantDirectory>().AddSingleton<ITenantDirectory, BusinessDirectory>();
        services.RemoveAll<IAuthorizer>().AddSingleton<IAuthorizer, OwnerAuthorizer>();
        services.RemoveAll<ITenantLocales>().AddScoped<ITenantLocales, BusinessLocales>();
    }
}
