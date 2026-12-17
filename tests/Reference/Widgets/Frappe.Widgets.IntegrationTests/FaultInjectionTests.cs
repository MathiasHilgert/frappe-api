using TUnit.Assertions.Enums;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// Kills the relay and the consumers at the two points where the database and the stream disagree, and asserts
/// on what the database holds afterwards: nothing lost, nothing done twice.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class FaultInjectionTests(WidgetsApp app)
{
    private static readonly string[] Consumers =
    [
        "widgets-WidgetAssembledSubscriber",
        "widgets-WidgetStatusChangedSubscriber",
    ];

    [Test]
    public async Task RelayKilledBetweenStreamAckAndMarkingTheRow_PublishesAgain_WithOneEffect()
    {
        var tenant = await app.NewTenantAsync();
        app.Faults.CrashRelayAfterStreamAck(tenant);

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await WaitForLedgerAsync(tenant, [id]);
        await SettleAsync();
        await Assert.That(app.Faults.RelayCrashes(tenant)).IsEqualTo(1);
        await Assert
            .That(await app.LedgerAsync(tenant, id.Value))
            .IsEquivalentTo(["assembled", "status:active"], CollectionOrdering.Matching);
        await WaitForOutboxAsync(tenant);
    }

    [Test]
    public async Task RelayKilledRepeatedlyMidBatch_LosesNothingAndRepeatsNothing()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        app.Faults.CrashRelayAfterStreamAck(tenant, times: 4);

        List<WidgetId> ids = [];
        for (var index = 0; index < 12; index++)
            ids.Add(await client.AssembleAsync($"Batch {index}"));

        await WaitForLedgerAsync(tenant, ids);
        await SettleAsync();
        await Assert.That(app.Faults.RelayCrashes(tenant)).IsEqualTo(4);
        await Assert.That(await LinesAsync(tenant)).IsEqualTo(24);
        await WaitForOutboxAsync(tenant);
    }

    [Test]
    public async Task ConsumerKilledBetweenCommitAndAck_IsRedelivered_AndTheInboxSkipsIt()
    {
        var tenant = await app.NewTenantAsync();
        app.Faults.CrashConsumerAfterCommit(tenant, times: 2);

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(app.Faults.ConsumerCrashes(tenant) == 2),
            "both consumers crash once"
        );
        await SettleAsync();
        await Assert
            .That(await app.LedgerAsync(tenant, id.Value))
            .IsEquivalentTo(["assembled", "status:active"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ConsumersKilledMidBatch_LoseNothingAndRepeatNothing()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        app.Faults.CrashConsumerAfterCommit(tenant, times: 7);

        List<WidgetId> ids = [];
        for (var index = 0; index < 12; index++)
            ids.Add(await client.AssembleAsync($"Batch {index}"));

        await WaitForLedgerAsync(tenant, ids);
        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(app.Faults.ConsumerCrashes(tenant) == 7),
            "the consumers crash seven times"
        );
        await SettleAsync();
        await Assert.That(await LinesAsync(tenant)).IsEqualTo(24);
    }

    [Test]
    [Arguments("repeat('x', 2 * 1024 * 1024)", "'a'")]
    [Arguments("'x'", "E'a\\r\\nb'")]
    public async Task MessageTheStreamCanNeverTake_IsSetAside_AndTheOnesBehindItArrive(string text, string correlation)
    {
        var tenant = await app.NewTenantAsync();
        var poison = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            VALUES ('{poison}', '{tenant}', 'frappe.widgets.widget.assembled.v1', 'frappe.widgets',
                    '"' || {text} || '"', now(), {correlation})
            """
        );

        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await WaitForLedgerAsync(tenant, [id]);
        await FrappeApp.WaitUntilAsync(
            async () => await UnpublishedAsync(tenant) == 1,
            "only the message that cannot be published is left"
        );
        var error = await app.ScalarAsOwnerAsync<string>(
            $"SELECT error FROM widgets.outbox_messages WHERE id = '{poison}'"
        );
        await Assert.That(error).IsNotNull();
        // The age of the outbox is an alert: the test leaves nothing behind that keeps it growing.
        await app.ExecuteAsOwnerAsync($"DELETE FROM widgets.outbox_messages WHERE id = '{poison}'");
    }

    private Task WaitForLedgerAsync(TenantId tenant, List<WidgetId> ids) =>
        FrappeApp.WaitUntilAsync(
            async () => await LinesAsync(tenant) >= ids.Count * 2,
            $"the ledger holds two lines for each of {ids.Count} widgets"
        );

    /// <summary>The relay marks a batch after publishing all of it, so a consumer can finish before the mark commits.</summary>
    private Task WaitForOutboxAsync(TenantId tenant) =>
        FrappeApp.WaitUntilAsync(
            async () => await UnpublishedAsync(tenant) == 0,
            "every outbox row is marked published"
        );

    private async Task SettleAsync()
    {
        foreach (var consumer in Consumers)
            await FrappeApp.WaitUntilAsync(
                () => app.Broker.IsSettledAsync("widgets", consumer),
                $"{consumer} has nothing left to deliver"
            );
    }

    private async Task<long> LinesAsync(TenantId tenant) =>
        await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.ledger_entries");

    private async Task<long> UnpublishedAsync(TenantId tenant) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}' AND published_at IS NULL"
        );
}
