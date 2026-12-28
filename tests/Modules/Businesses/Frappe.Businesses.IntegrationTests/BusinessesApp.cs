using System.Globalization;
using Frappe.Businesses.Infrastructure;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TUnit.Core.Interfaces;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>
/// The module on real PostgreSQL and NATS, started once per test session. The tenants are the businesses the tests create,
/// and who enters one is decided by the module: the stand-ins of the other fixtures are out of the way.
/// </summary>
public class BusinessesApp() : FrappeApp([new BusinessesModule()]), IAsyncInitializer
{
    public static IReadOnlyList<string> Languages { get; } = ["de", "en", "es", "es-AR", "fr", "it", "pt", "pt-BR"];

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public virtual Task InitializeAsync() => StartAsync();

    /// <summary>The languages of the hosts, so somebody from Argentina reads what is written for them.</summary>
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        foreach (var (index, language) in Languages.Index())
            settings[string.Create(CultureInfo.InvariantCulture, $"Localization:Content:{index}")] = language;
    }

    protected override void Configure(IServiceCollection services)
    {
        services.AddFrappeJobLauncher();
        services.RemoveAll<ITenantDirectory>().AddSingleton<ITenantDirectory, BusinessDirectory>();
        services.RemoveAll<IAuthorizer>().AddSingleton<IAuthorizer, OwnerAuthorizer>();
        services.RemoveAll<ITenantLocales>().AddScoped<ITenantLocales, BusinessLocales>();
    }
}
