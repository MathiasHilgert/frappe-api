using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Logging.Abstractions;

namespace Frappe.Platform.Scheduling.Tests;

public sealed class JobLauncherTests
{
    private const string Job = "probes.reconcile_pending_probes";

    private static readonly DateTimeOffset Tick = new(2026, 12, 15, 12, 5, 0, TimeSpan.Zero);

    [Test]
    [Arguments(0, 0)]
    [Arguments(JobLauncher.PageSize, 1)]
    [Arguments((2 * JobLauncher.PageSize) + 1, 3)]
    public async Task FanOut_AsksEveryTenantOnce_OneTransactionPerPage(int tenants, int transactions)
    {
        await using var world = new FakeWorld(tenants);

        var outcome = await Launcher(world).RunAsync(Job, Tick, CancellationToken.None);

        var asked = world.Appended.SelectMany(page => page).Select(message => message.Envelope).ToList();
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert.That(world.Appended.Count).IsEqualTo(transactions);
        await Assert.That(asked.Select(envelope => envelope.TenantId).Distinct().Count()).IsEqualTo(tenants);
        await Assert.That(asked.Count).IsEqualTo(tenants);
        await Assert
            .That(asked.Select(envelope => envelope.CorrelationId).Distinct(StringComparer.Ordinal).Count())
            .IsEqualTo(tenants);
        await Assert.That(world.Released).IsEqualTo(1);
    }

    [Test]
    [Arguments(Job, false)]
    [Arguments("probes.tidy", true)]
    public async Task TenantThatDoesNotWork_IsVisitedOnlyByAJobThatSaysSo(string job, bool isVisited)
    {
        await using var world = new FakeWorld(tenants: 2);

        await Launcher(world).RunAsync(job, Tick, CancellationToken.None);

        var asked = world.Appended.SelectMany(page => page).Select(message => message.Envelope.TenantId).ToList();
        await Assert.That(asked.Contains(world.Closed)).IsEqualTo(isVisited);
        await Assert.That(asked.Count).IsEqualTo(isVisited ? 3 : 2);
    }

    [Test]
    public async Task RunId_DependsOnTheJobTheTenantAndTheTick_AndOnNothingElse()
    {
        var tenant = new TenantId(Guid.CreateVersion7());
        var id = JobLauncher.RunId(Job, tenant, Tick);

        await Assert.That(JobLauncher.RunId(Job, tenant, Tick.ToOffset(TimeSpan.FromHours(-3)))).IsEqualTo(id);
        await Assert.That(JobLauncher.RunId("other", tenant, Tick)).IsNotEqualTo(id);
        await Assert.That(JobLauncher.RunId(Job, new(Guid.CreateVersion7()), Tick)).IsNotEqualTo(id);
        await Assert.That(JobLauncher.RunId(Job, tenant, Tick.AddSeconds(1))).IsNotEqualTo(id);
        await Assert.That(id.Version).IsEqualTo(8);
    }

    [Test]
    public async Task RunId_IsAWellFormedUuid_WhateverTheTick()
    {
        var ids = Enumerable.Range(0, 100).Select(seconds => JobLauncher.RunId(Job, null, Tick.AddSeconds(seconds)));

        // The two top bits of the variant are 10 in every RFC 9562 UUID.
        await Assert.That(ids.All(id => (id.Variant & 0b1100) == 0b1000)).IsTrue();
    }

    [Test]
    public async Task FailedTick_IsReported_NeverThrown_AndReleasesTheLock()
    {
        await using var world = new FakeWorld(tenants: 1) { Breaks = true };

        var outcome = await Launcher(world).RunAsync(Job, Tick, CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert.That(world.Released).IsEqualTo(1);
    }

    [Test]
    public async Task TickOfAnUnknownJob_OrOfOneStillRunning_IsSkipped()
    {
        await using var world = new FakeWorld(tenants: 1) { IsLocked = true };

        await Assert
            .That(await Launcher(world).RunAsync("probes.unknown", Tick, CancellationToken.None))
            .IsEqualTo(JobOutcome.Skipped);
        await Assert
            .That(await Launcher(world).RunAsync(Job, Tick, CancellationToken.None))
            .IsEqualTo(JobOutcome.Skipped);
        await Assert.That(world.Appended).IsEmpty();
    }

    private static JobLauncher Launcher(FakeWorld world) =>
        new(
            new JobCatalog([("probes", typeof(ReconcilePendingProbesJob)), ("probes", typeof(TidyJob))]),
            world,
            world,
            world,
            world,
            TimeProvider.System,
            NullLogger<JobLauncher>.Instance
        );
}
