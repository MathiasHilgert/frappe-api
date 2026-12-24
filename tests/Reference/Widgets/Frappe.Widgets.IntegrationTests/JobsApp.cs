using Frappe.Platform.Scheduling;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A database and a tenant directory of its own for the tests that run jobs: a fan-out reaches every active tenant
/// there is, and tests that share a fixture are each other's tenants.
/// </summary>
public class JobsApp : WidgetsApp
{
    /// <summary>The key of every test that runs a tick.</summary>
    public const string Key = "Jobs";

    /// <summary>Long enough for a test that repeats something: the window is over when the test says so.</summary>
    private const string AuditWindow = "01:00:00";

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["Audit:Repetitions:Window"] = AuditWindow;
    }

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        services.AddFrappeJobLauncher();
        services.AddPlatformJob<CountEveryWidgetJob>();
    }
}
