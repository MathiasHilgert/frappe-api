using Frappe.Audit.Infrastructure;
using Frappe.Platform.Testing;
using Frappe.Translations.Infrastructure;
using Frappe.Widgets.Infrastructure;
using TUnit.Core.Interfaces;

namespace Frappe.Audit.IntegrationTests;

/// <summary>
/// The module on real PostgreSQL and NATS, started once per test session, next to the reference module: what it does is
/// what the audit has to tell.
/// </summary>
public class AuditApp()
    : FrappeApp([new AuditModule(), new WidgetsModule(), new TranslationsModule()]),
        IAsyncInitializer
{
    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Widgets:Acme:WebhookSecret"] = "acme-signing-secret";
        settings["Widgets:Calibrator:BaseAddress"] = "https://calibrator.test/";
        settings["Widgets:Calibrator:ApiKey"] = "calibrator-key";
    }
}
