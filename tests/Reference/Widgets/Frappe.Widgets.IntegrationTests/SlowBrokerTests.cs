namespace Frappe.Widgets.IntegrationTests;

/// <summary>A broker that answers late, or not at all, costs time and nothing else.</summary>
[ClassDataSource<SlowBrokerApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(SlowBrokerTests))]
public sealed class SlowBrokerTests(SlowBrokerApp app)
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

    [Test]
    public async Task WhileTheRelayWaitsForTheBroker_NoRowIsLocked()
    {
        var tenant = await app.NewTenantAsync();
        app.Faults.HoldRelayAfterStreamAck(tenant);
        try
        {
            await WriteAsync(tenant);
            await app.Faults.RelayHeld(tenant).WaitAsync(Soon);

            var free = await app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM (SELECT id FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' FOR UPDATE SKIP LOCKED) AS free"
            );

            await Assert.That(free).IsEqualTo(1);
        }
        finally
        {
            app.Faults.ReleaseRelay(tenant);
        }

        await WaitUntilPublishedAsync(tenant);
        await Assert.That(app.Faults.TakenByStream(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task SlowMessage_DoesNotHoldBackTheOthersOfItsBatch()
    {
        var (slow, slower) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        app.Faults.HoldRelayAfterStreamAck(slow);
        app.Faults.HoldRelayAfterStreamAck(slower);
        try
        {
            await WriteAsync(slow, slower);

            // One after the other, the second would never be sent: nobody answers for the first.
            await Task.WhenAll(app.Faults.RelayHeld(slow), app.Faults.RelayHeld(slower)).WaitAsync(Soon);
        }
        finally
        {
            app.Faults.ReleaseRelay(slow);
            app.Faults.ReleaseRelay(slower);
        }

        await WaitUntilPublishedAsync(slow, slower);
    }

    [Test]
    public async Task MessageThatFails_IsTheOnlyOneOfItsBatchThatIsSentAgain()
    {
        var (arrives, fails) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        app.Faults.CrashRelayAfterStreamAck(fails, times: 3);

        await WriteAsync(arrives, fails);

        await WaitUntilPublishedAsync(arrives, fails);
        await Assert.That(app.Faults.TakenByStream(fails)).IsEqualTo(4);
        await Assert.That(app.Faults.TakenByStream(arrives)).IsEqualTo(1);
    }

    [Test]
    public async Task MessageNobodyAnswersFor_IsGivenUpOn_AndTheOthersAreMarked()
    {
        var (arrives, hangs) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        app.Faults.HoldRelayAfterStreamAck(hangs);
        try
        {
            await WriteAsync(arrives, hangs);

            await WaitUntilPublishedAsync(arrives);
            await Assert.That(await WaitingAsync(hangs)).IsEqualTo(1);
        }
        finally
        {
            app.Faults.ReleaseRelay(hangs);
        }

        await WaitUntilPublishedAsync(hangs);
        await Assert.That(app.Faults.TakenByStream(arrives)).IsEqualTo(1);
    }

    [Test]
    public async Task RelayKilledAfterTheStreamTookItsMessages_LeavesThemToTheNext_WithOneEffect()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        await WaitForLedgerAsync(tenant, id);
        await WaitUntilPublishedAsync(tenant);
        var taken = app.Faults.TakenByStream(tenant);

        // What a killed process leaves behind: the stream has the messages, and the rows are still under its claim.
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE widgets.outbox_messages
            SET published_at = NULL, claim_id = gen_random_uuid(), claimed_until = now() + interval '2 seconds'
            WHERE tenant_id = '{tenant}'
            """
        );
        var killed = TimeProvider.System.GetTimestamp();
        await WaitUntilPublishedAsync(tenant);

        await Assert.That(TimeProvider.System.GetElapsedTime(killed)).IsGreaterThan(TimeSpan.FromSeconds(1.5));
        await Assert.That(app.Faults.TakenByStream(tenant)).IsEqualTo(taken * 2);
        await FrappeApp.WaitUntilAsync(
            () => app.Broker.IsSettledAsync("widgets", "widgets-WidgetAssembledSubscriber"),
            "nothing is left to deliver"
        );
        await Assert.That((await app.LedgerAsync(tenant, id.Value)).Length).IsEqualTo(2);
    }

    [Test]
    public async Task FrozenBroker_KeepsNoTransactionOpen_AndEverythingArrivesOnceItIsBack()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        await app.FreezeBrokerAsync();
        WidgetId id;
        var oldest = 0d;
        try
        {
            id = await client.AssembleAsync();
            var started = TimeProvider.System.GetTimestamp();
            while (TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(3))
                oldest = Math.Max(oldest, await OldestIdleTransactionAsync());
        }
        finally
        {
            await app.ThawBrokerAsync();
        }

        await Assert.That(oldest).IsLessThan(1);
        await WaitUntilPublishedAsync(tenant);
        await WaitForLedgerAsync(tenant, id);
    }

    /// <summary>One message per tenant, in one transaction, so that the relay finds them together and in this order.</summary>
    private Task WriteAsync(params TenantId[] tenants)
    {
        var now = TimeProvider.System.GetUtcNow();
        var rows = tenants.Select(
            (tenant, index) =>
                $"('{Guid.CreateVersion7(now.AddMilliseconds(index))}', '{tenant}', 'frappe.widgets.widget.unread.v1', 'frappe.widgets', '1', now(), 'c')"
        );
        return app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            VALUES {string.Join(", ", rows)}
            """
        );
    }

    private Task WaitUntilPublishedAsync(params TenantId[] tenants) =>
        FrappeApp.WaitUntilAsync(
            async () =>
            {
                foreach (var tenant in tenants)
                {
                    if (await WaitingAsync(tenant) > 0)
                        return false;
                }

                return true;
            },
            "the messages are marked published"
        );

    private Task WaitForLedgerAsync(TenantId tenant, WidgetId id) =>
        FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, id.Value)).Length == 2,
            "the ledger of the new widget is written"
        );

    private async Task<long> WaitingAsync(TenantId tenant) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND published_at IS NULL"
        );

    private async Task<double> OldestIdleTransactionAsync() =>
        await app.ScalarAsOwnerAsync<double>(
            """
            SELECT coalesce(max(extract(epoch FROM clock_timestamp() - xact_start)), 0)::float8
            FROM pg_stat_activity WHERE state = 'idle in transaction'
            """
        );
}
