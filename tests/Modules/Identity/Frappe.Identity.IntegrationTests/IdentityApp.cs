using System.Collections.Concurrent;
using System.Globalization;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Identity.Infrastructure.Passwords;
using Frappe.Identity.IntegrationTests.Sessions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TUnit.Core.Interfaces;

namespace Frappe.Identity.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class IdentityApp() : FrappeApp([new IdentityModule()]), IAsyncInitializer
{
    public const string Console = "https://console.test/";

    /// <summary>
    /// What happens while a password is being checked against that hash, or while the hash of that password is made. It
    /// happens once.
    /// </summary>
    public ConcurrentDictionary<string, Func<Task>> WhileChecking { get; } = new(StringComparer.Ordinal);

    /// <summary>The links another module sent: the token of each one, and the address it went to.</summary>
    public ConcurrentDictionary<string, string> Links { get; } = new(StringComparer.Ordinal);

    internal JobLauncher Launcher => Services.GetRequiredService<JobLauncher>();

    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Identity:CodeKey"] = Convert.ToBase64String([.. Enumerable.Range(1, 32).Select(one => (byte)one)]);
        settings["Console:Address"] = Console;
        settings["Identity:LeakedPasswords:BaseAddress"] = LeaksServer.Address;
        settings["Api:StrictRateLimit:PermitLimit"] = 1_000_000.ToString(CultureInfo.InvariantCulture);
        settings["Api:MailRateLimit:PermitLimit"] = 1_000_000.ToString(CultureInfo.InvariantCulture);
    }

    protected override void Configure(IServiceCollection services)
    {
        services.AddHttpClient(nameof(ILeakedPasswords)).ConfigurePrimaryHttpMessageHandler(() => new LeaksServer());
        services.AddFrappeJobLauncher();
        services.AddSingleton<IAddressProof>(new KnownLinks(Links));
        services.Replace(
            ServiceDescriptor.Singleton<IPasswordHasher>(new WatchedHasher(new Argon2PasswordHasher(), WhileChecking))
        );
        services.Replace(
            ServiceDescriptor.Scoped<ICodeAllowance>(provider => new PatientAllowance(
                ActivatorUtilities.CreateInstance<CodeAllowance>(provider)
            ))
        );
    }
}
