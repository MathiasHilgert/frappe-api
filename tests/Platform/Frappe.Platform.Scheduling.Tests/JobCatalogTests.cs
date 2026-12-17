using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Scheduling.Tests;

public sealed class JobCatalogTests
{
    [Test]
    public async Task PerTenantJob_IsASubscriberOfItsOwnPrivateMessage()
    {
        var catalog = new JobCatalog([("probes", typeof(ReconcilePendingProbesJob))]);

        var job = catalog.Find("probes.reconcile_pending_probes")!;
        var subscriber = catalog.Subscribers.Single();

        await Assert.That(job.Cron).IsEqualTo("0 */5 * * * ?");
        await Assert.That(job.IsPerTenant).IsTrue();
        await Assert.That(subscriber.Message.Subject).IsEqualTo("frappe.probes._internal.job.reconcile_pending_probes");
        await Assert.That(subscriber.Consumer).IsEqualTo("probes-ReconcilePendingProbesJob");
        await Assert.That(subscriber.Trigger.Kind).IsEqualTo(TriggerKind.Job);
        await Assert.That(subscriber.Trigger.Message).IsEqualTo(typeof(Reconcile));
        await Assert.That(subscriber.Trigger.Policy).IsTypeOf<SystemAttribute>();
        await Assert.That(subscriber.Trigger.Consumer).IsEqualTo(subscriber.Consumer);
        await Assert.That(subscriber.RetryCodes).Contains("probes.later");
        await Assert.That(subscriber.Trigger.AlreadyHandledCodes).Contains("probes.done");
    }

    [Test]
    public async Task GlobalJob_IsNoSubscriber_AndAPlatformOneBelongsToNoModule()
    {
        var catalog = new JobCatalog([(null, typeof(SweepJob))]);

        await Assert.That(catalog.Find("platform.sweep")!.Module).IsNull();
        await Assert.That(catalog.Subscribers).IsEmpty();
    }

    [Test]
    [Arguments("probes", typeof(UnscheduledJob), "[Schedule]")]
    [Arguments("probes", typeof(UnscopedJob), "[PerTenant] or [Global]")]
    [Arguments("probes", typeof(TwiceScopedJob), "[PerTenant] or [Global]")]
    [Arguments(null, typeof(ReconcilePendingProbesJob), "[Global]")]
    public async Task JobThatDoesNotSayWhenAndForWhom_IsRejected(string? module, Type job, string says)
    {
        var failure = await Assert.That(() => new JobCatalog([(module, job)])).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(job.Name);
        await Assert.That(failure.Message).Contains(says);
    }

    [Test]
    public async Task TwoJobsWithOneName_AreRejected()
    {
        var act = () => new JobCatalog([("probes", typeof(SweepJob)), ("probes", typeof(Sweep))]);

        await Assert.That(act).Throws<InvalidOperationException>();
    }
}
