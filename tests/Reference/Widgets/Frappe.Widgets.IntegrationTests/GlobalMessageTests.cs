using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Nats;
using Frappe.Widgets.Application.Ledger.InspectWidget;
using Frappe.Widgets.Application.Materials.RepriceMaterial;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// An event travels with no tenant only when its contract says it is global. The composer, the relay and the
/// consumer each ask the contract, never the message.
/// </summary>
// GlobalTableTests turns row-level security on for material_prices for a moment; these tests write that table.
[NotInParallel(nameof(MigratorTests))]
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class GlobalMessageTests(WidgetsApp app)
{
    private const string Repriced = "frappe.widgets.material.repriced.v1";
    private const string Assembled = "frappe.widgets.widget.assembled.v1";
    private const string Consumer = "widgets-MaterialRepricedSubscriber";

    [Test]
    public async Task GlobalEvent_LeavesWithNoTenant_AndItsSubscriberRunsInNone_Once()
    {
        var material = NewMaterial();
        var platform = app.SystemInNoTenant();

        // The first price is not a change, and neither is the same price again: only one event leaves.
        await RepriceAsync(platform, material, 1);
        await RepriceAsync(platform, material, 2);
        await RepriceAsync(platform, material, 2);

        await FrappeApp.WaitUntilAsync(
            async () => await AnnouncedAsync(material) == 2,
            "the subscriber announces the new price"
        );
        await SettleAsync();
        await Assert.That(await OutboxAsync<long>(material, "count(*)")).IsEqualTo(1);
        await Assert.That(await OutboxAsync<long>(material, "count(tenant_id)")).IsEqualTo(0);
        await Assert.That(await OutboxAsync<string>(material, "max(subject)")).IsEqualTo(Repriced);
        var id = await OutboxAsync<Guid>(material, "max(id::text)::uuid");
        await Assert.That(await InboxAsync(id.ToString("D"), "count(*)")).IsEqualTo(1);
        await Assert.That(await InboxAsync(id.ToString("D"), "count(tenant_id)")).IsEqualTo(0);
    }

    [Test]
    public async Task GlobalEvent_RaisedInsideATenant_NeverCarriesThatTenant()
    {
        var material = NewMaterial();
        await RepriceAsync(app.SystemInNoTenant(), material, 1);
        var inTenant = app.SystemFor(await app.NewTenantAsync());

        await RepriceAsync(inTenant, material, 5);

        await FrappeApp.WaitUntilAsync(
            async () => await AnnouncedAsync(material) == 5,
            "the subscriber announces the new price"
        );
        await Assert.That(await OutboxAsync<long>(material, "count(*)")).IsEqualTo(1);
        await Assert.That(await OutboxAsync<long>(material, "count(tenant_id)")).IsEqualTo(0);
        await Assert.That(await OutboxAsync<long>(material, "count(locale)")).IsEqualTo(0);
    }

    [Test]
    public async Task MessageOfATenant_SentByWorkWithNoTenant_IsStillRefused()
    {
        var act = async () =>
            await app.SystemInNoTenant()
                .RunAsync<RepriceMaterial, ICommandHandler<RepriceMaterial, Result>, Result>(
                    (services, _) =>
                    {
                        services
                            .GetRequiredService<IMessageSender>()
                            .Send(new WidgetInspectionRequested(Guid.CreateVersion7()));
                        return ValueTask.FromResult(Result.Success);
                    }
                );

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("has no tenant");
    }

    [Test]
    [Arguments(Assembled, false, "ce-tenantid")]
    [Arguments(Repriced, true, "ce-tenantid")]
    public async Task Relay_RefusesARowWhoseTenantIsNotWhatItsContractSays(
        string subject,
        bool withTenant,
        string named
    )
    {
        var id = Guid.CreateVersion7();
        var tenant = withTenant ? $"'{await app.NewTenantAsync()}'" : "NULL";

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.outbox_messages (id, tenant_id, subject, source, payload, occurred_at, correlation_id)
            VALUES ('{id}', {tenant}, '{subject}', 'frappe.widgets', '{"{}"}', now(), 'by-hand');
            SELECT pg_notify('frappe_outbox', '')
            """
        );

        await FrappeApp.WaitUntilAsync(async () => await RefusalAsync(id) is not null, "the relay sets the row aside");
        await Assert.That(await RefusalAsync(id)).Contains(named);
        await Assert.That(await RefusalAsync(id)).Contains("not what the contract");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(published_at) FROM widgets.outbox_messages WHERE id = '{id}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    [Arguments(MessageHeaders.TenantId)]
    [Arguments("Ce-TenantId")]
    public async Task Consumer_RefusesAGlobalEventThatNamesATenant_HoweverTheHeaderIsWritten(string header)
    {
        var material = NewMaterial();
        await RepriceAsync(app.SystemInNoTenant(), material, 1);
        var tenant = await app.NewTenantAsync();
        var envelope = Envelope(Repriced);

        await app.Broker.PublishAsync(new MaterialRepricedV1(material.Value, 9), envelope, headers =>
            headers[header] = tenant.ToString()
        );

        var letter = await DeadLetterAsync(envelope.Id);
        await Assert.That(letter.Headers[DeadLetterHeaders.ErrorCode]).IsEqualTo(MessagingErrorCodes.MalformedEnvelope);
        await Assert.That(await AnnouncedAsync(material)).IsNull();
        await Assert.That(await InboxAsync(envelope.Id, "count(*)")).IsEqualTo(0);
    }

    [Test]
    public async Task Consumer_RefusesAMessageOfATenantThatNamesNone()
    {
        var envelope = Envelope(Assembled);

        await app.Broker.PublishAsync(
            new WidgetAssembledV1(Guid.CreateVersion7(), "Nobody's", 1, TimeProvider.System.GetUtcNow()),
            envelope
        );

        var letter = await DeadLetterAsync(envelope.Id);
        await Assert.That(letter.Headers[DeadLetterHeaders.ErrorCode]).IsEqualTo(MessagingErrorCodes.MalformedEnvelope);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.inbox_messages WHERE message_id = '{envelope.Id}'"
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task SameGlobalEventDeliveredTwice_HasOneEffect()
    {
        var material = NewMaterial();
        await RepriceAsync(app.SystemInNoTenant(), material, 1);
        var envelope = Envelope(Repriced);

        // Published by hand with no deduplication id, so the stream keeps both copies and the inbox has to decide.
        // The second copy says another price: had it run, it would show.
        await app.Broker.PublishAsync(new MaterialRepricedV1(material.Value, 7), envelope);
        await FrappeApp.WaitUntilAsync(async () => await AnnouncedAsync(material) == 7, "the price is announced");
        await app.Broker.PublishAsync(new MaterialRepricedV1(material.Value, 8), envelope);

        await SettleAsync();
        await Assert.That(await AnnouncedAsync(material)).IsEqualTo(7);
        await Assert.That(await InboxAsync(envelope.Id, "count(*)")).IsEqualTo(1);
        await Assert.That(await app.Broker.DeadLettersOfAsync("widgets", envelope.Id)).IsEmpty();
    }

    private static MaterialCode NewMaterial() => new($"m-{Guid.NewGuid():N}");

    private static MessageEnvelope Envelope(string subject) =>
        new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.widgets",
            Type = subject,
            Time = TimeProvider.System.GetUtcNow(),
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };

    private static async Task RepriceAsync(FrappeClient client, MaterialCode material, decimal perKilo)
    {
        var outcome = await client.SendAsync<RepriceMaterial, Result>(new(material, KiloPrice.Create(perKilo).Value));

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    private Task<decimal?> AnnouncedAsync(MaterialCode material) =>
        app.ScalarAsOwnerAsync<decimal?>(
            $"SELECT announced_per_kilo FROM widgets.material_prices WHERE id = '{material.Value}'"
        );

    private Task<T?> OutboxAsync<T>(MaterialCode material, string select) =>
        app.ScalarAsOwnerAsync<T>(
            $"SELECT {select} FROM widgets.outbox_messages WHERE aggregate_id = '{material.Value}'"
        );

    private async Task<long> InboxAsync(string messageId, string select) =>
        await app.ScalarAsOwnerAsync<long>(
            $"SELECT {select} FROM widgets.inbox_messages WHERE consumer = '{Consumer}' AND message_id = '{messageId}'"
        );

    private Task<string?> RefusalAsync(Guid id) =>
        app.ScalarAsOwnerAsync<string>($"SELECT error FROM widgets.outbox_messages WHERE id = '{id}'");

    private async Task<DeadLetter> DeadLetterAsync(string messageId)
    {
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersOfAsync("widgets", messageId)).Count > 0,
            "the message is dead-lettered"
        );
        return (await app.Broker.DeadLettersOfAsync("widgets", messageId))[0];
    }

    private Task SettleAsync() =>
        FrappeApp.WaitUntilAsync(
            () => app.Broker.IsSettledAsync("widgets", Consumer),
            $"{Consumer} has nothing left to deliver"
        );
}
