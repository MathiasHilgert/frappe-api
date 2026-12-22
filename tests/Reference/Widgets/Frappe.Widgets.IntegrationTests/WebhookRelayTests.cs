using System.Net;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Messaging;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A stored webhook becomes one message for the tenant its external reference names, and the module's subscriber
/// does the work once, however often the provider delivers it.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class WebhookRelayTests(WidgetsApp app)
{
    private const string Consumer = "widgets-WidgetInspectionRequestedSubscriber";

    [Test]
    public async Task Webhook_DeliveredManyTimes_HasOneEffect_InTheTenantItNames()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var id = NewId();
        var body = Due(tenant, widget.Value);

        // Together, and again once the work is done: the row outlives its payload to recognise the repetition.
        var together = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => DeliverAsync(id, body)));
        await WaitForInspectionAsync(tenant, widget.Value);
        var late = await DeliverAsync(id, body);
        await SettleAsync();

        await Assert.That(together.Append(late)).ContainsOnly(status => status == HttpStatusCode.OK);
        await Assert.That(await InspectionsAsync(tenant, widget.Value)).IsEqualTo(1);
        await Assert.That(await CountAsync(id, "true")).IsEqualTo(1);
    }

    [Test]
    public async Task ProcessedWebhook_LosesItsPayload_AndKeepsItsTenant()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var id = NewId();

        await DeliverAsync(id, Due(tenant, widget.Value));
        await WaitForInspectionAsync(tenant, widget.Value);

        await Assert
            .That(
                await CountAsync(
                    id,
                    $"payload IS NULL AND key_id IS NULL AND error IS NULL AND processed_at IS NOT NULL AND tenant_id = '{tenant.Value:D}'"
                )
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task UnsignedWebhook_IsAnswered401_AndHasNoEffect()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var id = NewId();

        var status = await DeliverAsync(id, Due(tenant, widget.Value), signed: false);
        await ProcessAnotherAsync();

        await Assert.That(status).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await CountAsync(id, "true")).IsEqualTo(0);
        await Assert.That(await InspectionsAsync(tenant, widget.Value)).IsEqualTo(0);
    }

    [Test]
    public async Task WebhookThatNamesATenant_NeverReachesAnotherTenantsWidget()
    {
        var owner = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(owner).AssembleAsync();

        await DeliverAsync(NewId(), Due(other, widget.Value));

        // The work runs in the tenant the reference names, where row-level security hides the widget.
        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("widgets", other)).Count == 1,
            "the message for the wrong tenant is dead-lettered"
        );
        await Assert.That(await InspectionsAsync(owner, widget.Value)).IsEqualTo(0);
        await Assert.That(await InspectionsAsync(other, widget.Value)).IsEqualTo(0);
    }

    [Test]
    public async Task NotificationTheModuleIgnores_IsProcessedWithoutAMessage()
    {
        var id = NewId();

        await DeliverAsync(id, """{ "event": "invoice.created" }""");
        await WaitForAsync(id, "processed_at IS NOT NULL");

        await Assert.That(await CountAsync(id, "payload IS NULL AND tenant_id IS NULL AND error IS NULL")).IsEqualTo(1);
    }

    [Test]
    [Arguments("""{ "inspection": "passed" }""", "names no event")]
    [Arguments("""{ "event": "inspection.due" }""", "external reference")]
    [Arguments("""{ "event": "inspection.due", "reference": "nobody:nothing" }""", "external reference")]
    [Arguments("not json", "JsonException")]
    [Arguments(
        """{ "event": "inspection.due", "reference": "00000000-0000-0000-0000-000000000000:0193a5b0-7c1e-7d2a-8f3b-1a2b3c4d5e6f" }""",
        ""
    )]
    public async Task WebhookThatCannotBeTranslated_IsRefused_KeepsItsPayload_AndBlocksNoOther(
        string body,
        string reason
    )
    {
        var id = NewId();

        await DeliverAsync(id, body);
        await WaitForAsync(id, "error IS NOT NULL");
        await ProcessAnotherAsync();

        var error = await app.ScalarAsOwnerAsync<string>(
            $"SELECT error FROM widgets.webhook_inbox WHERE notification_id = '{id}'"
        );
        await Assert.That(error!).Contains(reason);
        await Assert.That(await CountAsync(id, "processed_at IS NULL")).IsEqualTo(1);
        await Assert
            .That(await app.ReadWebhookAsync("widgets", "acme", id))
            .IsEquivalentTo(Encoding.UTF8.GetBytes(body));
    }

    [Test]
    public async Task PayloadThatDoesNotDecrypt_IsRefused_AndBlocksNoOther()
    {
        var id = NewId();

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.webhook_inbox (provider, notification_id, payload, key_id, received_at)
            VALUES ('acme', '{id}', decode(repeat('00', 40), 'hex'), 'k1', '2000-01-01T00:00:00Z')
            """
        );
        await WaitForAsync(id, "error IS NOT NULL");
        await ProcessAnotherAsync();

        await Assert
            .That(await CountAsync(id, "error LIKE '%decrypted%' AND payload IS NOT NULL AND processed_at IS NULL"))
            .IsEqualTo(1);
    }

    [Test]
    [Arguments(UnserializableTranslator.ProviderName, "NotSupportedException")]
    [Arguments(GlobalTranslator.ProviderName, "belongs to no tenant")]
    public async Task MessageThatCannotLeave_IsRefused_KeepsItsPayload_AndBlocksNoOther(string provider, string reason)
    {
        var id = NewId();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IWebhookInbox>()
                .StoreAsync(new WebhookNotification("widgets", provider, id), "{}"u8.ToArray(), CancellationToken.None);
        }

        await WaitForAsync(id, $"error LIKE '%{reason}%'");
        await ProcessAnotherAsync();

        await Assert.That(await CountAsync(id, "payload IS NOT NULL AND processed_at IS NULL")).IsEqualTo(1);
    }

    [Test]
    public async Task WebhookOfAProviderThisHostCannotTranslate_StaysInTheQueue()
    {
        var id = NewId();

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO widgets.webhook_inbox (provider, notification_id, payload, key_id, received_at)
            VALUES ('newer', '{id}', decode(repeat('00', 40), 'hex'), 'k1', '2000-01-01T00:00:00Z')
            """
        );
        await ProcessAnotherAsync();

        await Assert
            .That(await CountAsync(id, "error IS NULL AND processed_at IS NULL AND payload IS NOT NULL"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task RefusedWebhook_IsNeverTakenAgain_ByItself()
    {
        var id = NewId();
        await DeliverAsync(id, """{ "inspection": "passed" }""");
        await WaitForAsync(id, "error IS NOT NULL");

        // Were the relay to read it again, it would write its own reason over this one.
        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.webhook_inbox SET error = 'seen by support' WHERE notification_id = '{id}'"
        );
        await ProcessAnotherAsync();

        await Assert.That(await CountAsync(id, "error = 'seen by support'")).IsEqualTo(1);
    }

    [Test]
    public async Task ManyRelaysAtOnce_ShareTheWebhooks_AndEachHasOneEffect()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        var store = app.Services.GetRequiredService<IWebhookStore>();
        const int Webhooks = 40;
        using var delivered = new CancellationTokenSource();

        // Worker replicas, all looking at the same inbox while the webhooks arrive.
        var relays = Enumerable
            .Range(0, 8)
            .Select(_ =>
                Task.Run(async () =>
                {
                    while (!delivered.IsCancellationRequested)
                        await store.RelayAsync("widgets", batchSize: 10, CancellationToken.None);
                })
            )
            .ToArray();
        await Task.WhenAll(Enumerable.Range(0, Webhooks).Select(_ => DeliverAsync(NewId(), Due(tenant, widget.Value))));
        await FrappeApp.WaitUntilAsync(
            async () => await InspectionsAsync(tenant, widget.Value) >= Webhooks,
            "every webhook had its effect"
        );
        await delivered.CancelAsync();
        await Task.WhenAll(relays);
        await SettleAsync();

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant.Value:D}' AND subject LIKE '%inspection.requested'"
                )
            )
            .IsEqualTo(Webhooks);
        await Assert.That(await InspectionsAsync(tenant, widget.Value)).IsEqualTo(Webhooks);
    }

    [Test]
    public async Task WebhookOfOneModule_NeverBecomesAPrivateMessageOfAnother()
    {
        // Another module's inbox, receiving a webhook whose translation is a private message of Widgets.
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE SCHEMA strangers;
            CREATE TABLE strangers.webhook_inbox (LIKE widgets.webhook_inbox INCLUDING ALL);
            CREATE TABLE strangers.outbox_messages (LIKE widgets.outbox_messages INCLUDING ALL);
            GRANT USAGE ON SCHEMA strangers TO {FrappeApp.RuntimeRole};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA strangers TO {FrappeApp.RuntimeRole};
            """
        );
        try
        {
            var body = Encoding.UTF8.GetBytes(Due(await app.NewTenantAsync(), Guid.CreateVersion7()));
            await using var scope = app.Services.CreateAsyncScope();
            await scope
                .ServiceProvider.GetRequiredService<IWebhookInbox>()
                .StoreAsync(new WebhookNotification("strangers", "acme", NewId()), body, CancellationToken.None);

            var claimed = await app
                .Services.GetRequiredService<IWebhookStore>()
                .RelayAsync("strangers", batchSize: 10, CancellationToken.None);

            var error = await app.ScalarAsOwnerAsync<string>("SELECT error FROM strangers.webhook_inbox");
            await Assert.That(claimed).IsEqualTo(1);
            await Assert.That(error!).Contains("private to the module 'widgets'");
            await Assert
                .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM strangers.outbox_messages"))
                .IsEqualTo(0);
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP SCHEMA strangers CASCADE");
        }
    }

    [Test]
    public async Task RefusedWebhook_WhoseErrorIsCleared_IsTakenAgain()
    {
        var id = NewId();
        await DeliverAsync(id, """{ "inspection": "passed" }""");
        await WaitForAsync(id, "error LIKE '%names no event%'");

        await app.ExecuteAsOwnerAsync(
            $"UPDATE widgets.webhook_inbox SET error = NULL, key_id = 'gone' WHERE notification_id = '{id}'"
        );

        // Another reason than the first time: the relay read the row again.
        await WaitForAsync(id, "error LIKE '%decrypted%'");
    }

    private static string NewId() => $"evt_{Guid.CreateVersion7():N}";

    private static string Due(TenantId tenant, Guid widget) =>
        $$"""{ "event": "inspection.due", "reference": "{{tenant.Value:D}}:{{widget:D}}" }""";

    private async Task<HttpStatusCode> DeliverAsync(string id, string body, bool signed = true)
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/webhooks/acme", UriKind.Relative));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        request.Headers.Add("Acme-Notification-Id", id);
        if (signed)
        {
            request.Headers.Add(
                "Acme-Signature",
                Convert.ToHexStringLower(
                    HMACSHA256.HashData(
                        Encoding.UTF8.GetBytes(WidgetsApp.AcmeSecret),
                        Encoding.UTF8.GetBytes($"{id}.{body}")
                    )
                )
            );
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>A whole webhook, from delivery to effect: whatever was queued before it had its turn.</summary>
    private async Task ProcessAnotherAsync()
    {
        var tenant = await app.NewTenantAsync();
        var widget = await app.WidgetsClientFor(tenant).AssembleAsync();
        await DeliverAsync(NewId(), Due(tenant, widget.Value));
        await WaitForInspectionAsync(tenant, widget.Value);
        await SettleAsync();
    }

    private Task SettleAsync() =>
        FrappeApp.WaitUntilAsync(
            () => app.Broker.IsSettledAsync("widgets", Consumer),
            "the inspection subscriber has nothing left to deliver"
        );

    private Task WaitForInspectionAsync(TenantId tenant, Guid widget) =>
        FrappeApp.WaitUntilAsync(
            async () => await InspectionsAsync(tenant, widget) > 0,
            "the subscriber inspects the widget"
        );

    private Task WaitForAsync(string id, string condition) =>
        FrappeApp.WaitUntilAsync(async () => await CountAsync(id, condition) == 1, $"the webhook has {condition}");

    private async Task<int> InspectionsAsync(TenantId tenant, Guid widget) =>
        (await app.LedgerAsync(tenant, widget)).Count(kind =>
            string.Equals(kind, "inspected", StringComparison.Ordinal)
        );

    private Task<long> CountAsync(string id, string condition) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.webhook_inbox WHERE notification_id = '{id}' AND ({condition})"
        );
}
