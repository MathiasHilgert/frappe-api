using Frappe.Api;
using Frappe.Hosting.Defaults;
using Frappe.Jobs;
using Frappe.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A database that is frozen keeps its connections, takes new ones and answers nothing: it is worse than one that is
/// gone. A host that has to stop meanwhile does not wait for it, or its container is killed.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.None)]
public sealed class FrozenDatabaseTests(HostsApp app)
{
    /// <summary>When the container of a host is killed. The host gives its own work 30 seconds to end.</summary>
    private static readonly TimeSpan Killed = TimeSpan.FromSeconds(40);

    [Test]
    [Arguments(typeof(WorkerHost))]
    [Arguments(typeof(JobsHost))]
    public async Task HostThatIsToldToStop_Ends_BeforeItsContainerIsKilled(Type host)
    {
        using HostProcess process = new(host, Settings());
        var port = await process.StartedAsync();

        // The probe waits seconds for an answer, and by then the host has asked the database for several things.
        await app.FreezeDatabaseAsync();
        await Assert.That(await HealthProbe.ProbeAsync(port)).IsFalse();
        var exitCode = await process.StopAsync(Killed);

        await Assert.That(exitCode).IsEqualTo(0).Because(process.Output);
    }

    /// <summary>It has not started, so nothing of it is running: that it gives up is no error.</summary>
    [Test]
    public async Task ClockThatIsToldToStop_WhileItStarts_EndsWithoutAnError()
    {
        await app.FreezeDatabaseAsync();
        using HostProcess process = new(typeof(JobsHost), Settings());
        await process.SaysAsync("Quartz");

        var exitCode = await process.StopAsync(Killed);

        await Assert.That(exitCode).IsEqualTo(0).Because(process.Output);
    }

    /// <summary>The driver holds up whoever cancels a question, and the probe of a container waits little for the answer.</summary>
    [Test]
    public async Task CheckOfTheDatabase_SaysSoon_ThatItIsDown()
    {
        await using var api = new HostFactory<ApiHost>(app);
        var health = api.Services.GetRequiredService<HealthCheckService>();
        await Assert.That(await AskAsync(health)).IsEqualTo(HealthStatus.Healthy);

        await app.FreezeDatabaseAsync();

        // The first asks on a connection that was open, and the next on a new one.
        await Assert.That(await AskAsync(health)).IsEqualTo(HealthStatus.Unhealthy);
        await Assert.That(await AskAsync(health)).IsEqualTo(HealthStatus.Unhealthy);
    }

    private static async Task<HealthStatus> AskAsync(HealthCheckService health)
    {
        var report = await health
            .CheckHealthAsync(check => check.Name is "postgresql")
            .WaitAsync(HealthProbe.Timeout, TimeProvider.System);
        return report.Status;
    }

    private Dictionary<string, string?> Settings() =>
        new(app.Settings, StringComparer.Ordinal)
        {
            ["DOTNET_ENVIRONMENT"] = "Development",
            ["Messaging:PollInterval"] = "00:00:00.100",
            ["Scheduler:CheckinInterval"] = "00:00:01",
        };
}
