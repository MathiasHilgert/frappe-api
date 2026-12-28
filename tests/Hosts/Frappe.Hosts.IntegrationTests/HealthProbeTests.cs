using Frappe.Api;
using Frappe.Hosting.Defaults;
using Frappe.Hosting.Defaults.Internal;
using Frappe.Jobs;
using Frappe.Platform.Dependencies;
using Frappe.Worker;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What a container hears of its host. It asks over a real connection, and gives up after a while.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class HealthProbeTests(HostsApp app)
{
    [Test]
    [Arguments(Criticality.Optional, true)]
    [Arguments(Criticality.Degradable, true)]
    [Arguments(Criticality.Critical, false)]
    public async Task DependencyThatNeverAnswers_MakesTheContainerUnhealthy_OnlyWhenItIsCritical(
        Criticality criticality,
        bool isHealthy
    )
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddFrappeHealth();
        builder.Services.AddDependency<SilentCheck>("silent", criticality);
        await using var host = builder.Build();
        await host.StartAsync();

        var answer = await HealthProbe.ProbeAsync(new Uri(host.Urls.Single()).Port);

        await Assert.That(answer).IsEqualTo(isHealthy);
    }

    /// <summary>
    /// A check that may take as long as the probe waits is a healthy container that is started again. It takes its turn: its
    /// Worker is a real one, and would take the messages of another test and stop with them in hand.
    /// </summary>
    [Test]
    [NotInParallel(HostsApp.WorkerKey)]
    public async Task NoCheckOfAHost_TakesAsLongAsTheProbeWaits()
    {
        await using var api = new HostFactory<ApiHost>(app);
        await using var jobs = new HostFactory<JobsHost>(app);
        await using var worker = new HostFactory<WorkerHost>(app);

        var checks = ((IServiceProvider[])[api.Services, jobs.Services, worker.Services])
            .SelectMany(host => host.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations)
            .ToList();

        await Assert.That(checks).IsNotEmpty();
        await Assert.That(checks).All(check => check.Timeout < HealthProbe.Timeout);
    }
}
