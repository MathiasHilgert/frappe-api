using System.Diagnostics;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Dependencies.Tests;

public sealed class DependencyModelTests
{
    [Test]
    [Arguments(Criticality.Critical, HealthStatus.Unhealthy)]
    [Arguments(Criticality.Degradable, HealthStatus.Degraded)]
    [Arguments(Criticality.Optional, HealthStatus.Healthy)]
    public async Task DependencyDown_AffectsReadinessByItsCriticality(Criticality criticality, HealthStatus expected)
    {
        await using var provider = Provider(criticality);
        provider.GetRequiredService<SwitchableCheck>().Up = false;

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        await Assert.That(report.Status).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Criticality.Critical)]
    [Arguments(Criticality.Degradable)]
    [Arguments(Criticality.Optional)]
    public async Task DependencyUp_IsHealthy(Criticality criticality)
    {
        await using var provider = Provider(criticality);

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        await Assert.That(report.Status).IsEqualTo(HealthStatus.Healthy);
    }

    [Test]
    public async Task CheckThatThrows_MeansDown_AndNothingItSaidIsReported()
    {
        await using var provider = Provider(Criticality.Critical);
        provider.GetRequiredService<SwitchableCheck>().Throws = true;

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        var entry = report.Entries["gateway"];
        await Assert.That(entry.Status).IsEqualTo(HealthStatus.Unhealthy);
        await Assert.That(entry.Description).IsEqualTo("critical dependency unavailable");
        await Assert.That(entry.Exception).IsNull();
    }

    [Test]
    [Arguments(Criticality.Critical, 5)]
    [Arguments(Criticality.Degradable, 5)]
    [Arguments(Criticality.Optional, 1)]
    public async Task Dependency_IsWaitedFor_AsLongAsItsAnswerMatters(Criticality criticality, int seconds)
    {
        await using var provider = Provider(criticality);

        var registration = provider
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations.Single();

        // What an optional dependency answers changes nothing of readiness, so a probe does not wait long for it.
        await Assert.That(registration.Timeout).IsEqualTo(TimeSpan.FromSeconds(seconds));
    }

    [Test]
    public async Task OptionalDependencyThatHangs_IsGivenUpSoon_AndReadinessStaysHealthy()
    {
        await using var provider = Provider(Criticality.Optional);
        provider.GetRequiredService<SwitchableCheck>().Hangs = true;
        var started = Stopwatch.GetTimestamp();

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        await Assert.That(report.Status).IsEqualTo(HealthStatus.Healthy);
        await Assert.That(report.Entries["gateway"].Description).IsEqualTo("optional dependency unavailable");
        await Assert.That(Stopwatch.GetElapsedTime(started)).IsLessThan(TimeSpan.FromSeconds(3));
    }

    [Test]
    public async Task RequiredPort_IsUnavailable_OnceItsDependencyWasSeenDown_AndAvailableAgainWhenItIsBack()
    {
        await using var provider = Provider(Criticality.Degradable);
        var health = provider.GetRequiredService<IDependencyHealth>();
        var check = provider.GetRequiredService<SwitchableCheck>();
        var checks = provider.GetRequiredService<HealthCheckService>();

        // Never checked: a dependency is not presumed down.
        await Assert.That(health.IsAvailable(typeof(IGateway))).IsTrue();

        check.Up = false;
        await checks.CheckHealthAsync();
        await Assert.That(health.IsAvailable(typeof(IGateway))).IsFalse();
        await Assert.That(health.IsAvailable(typeof(string))).IsTrue();

        check.Up = true;
        await checks.CheckHealthAsync();
        await Assert.That(health.IsAvailable(typeof(IGateway))).IsTrue();
    }

    [Test]
    public async Task DependencyDeclaredTwice_IsCheckedOnce()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDependency<SwitchableCheck>("gateway", Criticality.Critical);
        services.AddDependency<SwitchableCheck>("gateway", Criticality.Critical);
        await using var provider = services.BuildServiceProvider();

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        await Assert.That(report.Entries.Count).IsEqualTo(1);
        await Assert.That(provider.GetServices<DependencyRegistration>().Count()).IsEqualTo(1);
    }

    private static ServiceProvider Provider(Criticality criticality)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDependency<SwitchableCheck>("gateway", criticality, typeof(IGateway));
        return services.BuildServiceProvider();
    }
}
