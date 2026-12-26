using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Testing;
using Frappe.Widgets.Contracts.Events;
using Frappe.Worker;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A Worker that is told to stop finishes what it has in hand, and what it cannot finish is not lost.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(HostsApp.WorkerKey)]
public sealed class GracefulShutdownTests(HostsApp app)
{
    private const string Consumer = "widgets-WidgetAssembledSubscriber";

    [Test]
    public async Task MessageInFlight_IsFinishedBeforeTheHostStops()
    {
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();
        app.Faults.HoldConsumerAfterCommit(tenant);
        var host = new HostFactory<WorkerHost>(app);
        using var client = host.CreateClient();
        await PublishAsync(tenant, widget);
        await app.Faults.ConsumerHeld(tenant);

        var stopping = host.DisposeAsync().AsTask();

        // The host waits for the message it has in hand...
        var waited = await Assert
            .That(() => stopping.WaitAsync(TimeSpan.FromMilliseconds(500)))
            .Throws<TimeoutException>();
        await Assert.That(waited).IsNotNull();

        // ...and once that message is acknowledged, it stops.
        app.Faults.ReleaseConsumer(tenant);
        await stopping.WaitAsync(TimeSpan.FromSeconds(20));
        await Assert.That(await app.Broker.IsSettledAsync("widgets", Consumer)).IsTrue();
        await Assert.That(await LedgerAsync(tenant, widget)).IsEqualTo(1);
    }

    [Test]
    public async Task MessageStillInFlightAfterTheGracePeriod_IsHandedBack_AndTheNextWorkerRepeatsNothing()
    {
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();
        app.Faults.HoldConsumerAfterCommit(tenant);
        var grace = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Messaging:ShutdownGrace"] = "00:00:00.300",
        };
        var host = new HostFactory<WorkerHost>(app, overrides: grace);
        using (host.CreateClient())
        {
            await PublishAsync(tenant, widget);
            await app.Faults.ConsumerHeld(tenant);
        }

        // Never released: the grace period ends first and the delivery is negatively acknowledged.
        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        app.Faults.ReleaseConsumer(tenant);

        await using var next = new HostFactory<WorkerHost>(app);
        using var _ = next.CreateClient();
        await FrappeApp.WaitUntilAsync(
            () => app.Broker.IsSettledAsync("widgets", Consumer),
            "the message is redelivered and settled"
        );
        await Assert.That(await LedgerAsync(tenant, widget)).IsEqualTo(1);
    }

    /// <summary>The database may go away in the same moment, and a host that ends with an error looks like one that broke.</summary>
    [Test]
    public async Task MeasureThatFailsWhileTheHostStops_DoesNotEndItWithAnError()
    {
        OutboxThatFailsWhenTheHostStops outbox = new();
        var host = new HostFactory<WorkerHost>(app, configure: services => services.AddSingleton<IOutboxStore>(outbox));
        using (host.CreateClient())
            await outbox.Measuring.WaitAsync(TimeSpan.FromSeconds(20));

        var stopping = host.DisposeAsync().AsTask();

        await Assert.That(() => stopping.WaitAsync(TimeSpan.FromSeconds(20))).ThrowsNothing();
    }

    [Test]
    public async Task RelayThatWaitsForTheBroker_GivesItsRowsBack_BeforeTheHostStops()
    {
        var tenant = await app.NewTenantAsync();
        app.Faults.HoldRelayAfterStreamAck(tenant);
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            VALUES ('{Guid.CreateVersion7()}', '{tenant}', 'frappe.widgets.widget.unread.v1', 'frappe.widgets', '1', now(), 'c')
            """
        );
        var host = new HostFactory<WorkerHost>(app);
        using (host.CreateClient())
        {
            await app.Faults.RelayHeld(tenant);
            await Assert.That(await RowsAsync("claimed_until > now()")).IsEqualTo(1);
        }

        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        app.Faults.ReleaseRelay(tenant);

        await Assert.That(await RowsAsync("published_at IS NULL AND claim_id IS NULL")).IsEqualTo(1);
        await app.ExecuteAsOwnerAsync($"DELETE FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'");

        Task<long> RowsAsync(string state) =>
            app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND {state}"
            );
    }

    private async Task PublishAsync(TenantId tenant, Guid widget)
    {
        await FrappeApp.WaitUntilAsync(() => app.Broker.HasStreamAsync("widgets"), "the Worker declares the stream");
        await app.Broker.PublishAsync(
            new WidgetAssembledV1(widget, "In flight", 1, TimeProvider.System.GetUtcNow()),
            new MessageEnvelope
            {
                Id = Guid.CreateVersion7().ToString("D"),
                Source = "frappe.widgets",
                Type = "frappe.widgets.widget.assembled.v1",
                Time = TimeProvider.System.GetUtcNow(),
                TenantId = tenant,
                CorrelationId = Guid.CreateVersion7().ToString("N"),
            }
        );
    }

    private Task<long> LedgerAsync(TenantId tenant, Guid widget) =>
        app.ScalarAsRuntimeAsync<long>(
            tenant,
            $"SELECT count(*) FROM widgets.ledger_entries WHERE widget_id = '{widget:D}'"
        );
}
