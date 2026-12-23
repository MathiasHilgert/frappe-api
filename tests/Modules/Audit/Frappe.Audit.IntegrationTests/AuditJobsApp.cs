using Frappe.Platform.Scheduling;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Audit.IntegrationTests;

/// <summary>
/// A database of its own for what looks after the whole audit, whoever its entries are of. Its tests run one at a time.
/// </summary>
public sealed class AuditJobsApp : AuditApp
{
    public const string Key = "AuditJobs";

    /// <summary>A key that was current once and is still needed to read what it protected.</summary>
    public const string RetiredKey = "k0";

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    protected override bool RunsMessaging => false;

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["PersonalData:Keys:" + RetiredKey] = Convert.ToBase64String(
            System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)
        );
    }

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        services.AddFrappeJobLauncher();
    }
}
