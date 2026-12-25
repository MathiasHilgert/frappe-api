using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A description that is translated on its own, end to end over real messages: the widget asks, the module that translates
/// waits, and each answer finds the widget as it is then.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class TranslateOnItsOwnTests(WidgetsApp app)
{
    private const string Due = "frappe.translations._internal.request.due";

    [Test]
    public async Task Description_IsTranslatedToEveryLanguage_ThoughNobodyAsked()
    {
        var text = Text();
        var (client, tenant, id) = await DescribedAsync(text);
        using var _ = client;

        await FireAsync(tenant);

        await WaitForAsync(client, id, 6);
        var seen = Seen(await DescriptionAsync(client, id));
        await Assert.That(seen).Contains($"en machine EN-US: {text}");
        await Assert.That(seen).Contains($"pt-BR machine PT-BR: {text}");
    }

    [Test]
    public async Task ThreeQuickChanges_PayForTheLast_AndAPersonsIsNotAskedFor()
    {
        string[] texts = [Text(), Text(), Text()];
        var (client, tenant, id) = await DescribedAsync(texts[0]);
        using var _ = client;
        using var written = await client.PutAsJsonAsync(
            Route(id, "description/translations/en"),
            new { text = "By hand" }
        );
        using var second = await DescribeAsync(client, id, texts[1], "automatic");
        using var third = await DescribeAsync(client, id, texts[2], "automatic");
        await WaitForRequestAsync(tenant, texts[2]);

        // Each change that arrived in order set an alarm, and the ones before the last find another text.
        while (await WaitingAsync(tenant) > 0)
            await FireAsync(tenant);

        await WaitForAsync(client, id, 6);
        await Assert.That(app.Translator.AskedOf(texts[0])).IsEmpty();
        await Assert.That(app.Translator.AskedOf(texts[1])).IsEmpty();
        await Assert.That(app.Translator.AskedOf(texts[2])).IsEquivalentTo(["DE", "FR", "IT", "PT-BR", "PT-PT"]);
        await Assert.That(Seen(await DescriptionAsync(client, id))).Contains("en person By hand");
    }

    [Test]
    public async Task TextSavedAgainAsItWas_DoesNotHideTheNextChange()
    {
        var (first, last) = (Text(), Text());
        var (client, tenant, id) = await DescribedAsync(first);
        using var _ = client;
        using var again = await DescribeAsync(client, id, first, "automatic");
        using var nothing = await client.DeleteAsync(Route(id, "description/translations/en"));
        using var changed = await DescribeAsync(client, id, last, "automatic");
        await WaitForRequestAsync(tenant, last);

        while (await WaitingAsync(tenant) > 0)
            await FireAsync(tenant);

        await WaitForAsync(client, id, 6);
        await Assert.That(app.Translator.AskedOf(first)).IsEmpty();
        await Assert.That(Seen(await DescriptionAsync(client, id))).Contains($"en machine EN-US: {last}");
    }

    [Test]
    [Arguments("manual")]
    [Arguments("original")]
    public async Task TextThatIsNoLongerTranslatedOnItsOwn_IsNotPaidFor(string mode)
    {
        var text = Text();
        var (client, tenant, id) = await DescribedAsync(text);
        using var _ = client;

        using var changed = await DescribeAsync(client, id, text, mode);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM translations.request_languages WHERE tenant_id = '{tenant}'"
                ) == 0,
            "no language waits"
        );
        while (await WaitingAsync(tenant) > 0)
            await FireAsync(tenant);

        await Assert.That(app.Translator.AskedOf(text)).IsEmpty();
        await Assert.That(Seen(await DescriptionAsync(client, id))).IsEmpty();
    }

    [Test]
    [Arguments("manual")]
    [Arguments("original")]
    public async Task AnswerThatWasOnItsWay_IsNotTakenByATextOfAnotherMode(string mode)
    {
        var text = Text();
        var (client, tenant, id) = await DescribedAsync(text);
        using var _ = client;
        app.Translator.Meanwhile(text, async () =>
        {
            using var changed = await DescribeAsync(client, id, text, mode);
        });

        await FireAsync(tenant);
        await WaitForAnswersAsync(tenant);

        await Assert.That(app.Translator.AskedOf(text)).IsNotEmpty();
        await Assert.That(Seen(await DescriptionAsync(client, id))).IsEmpty();
    }

    [Test]
    public async Task PersonsTranslationThatIsDeleted_IsMadeByAMachineAgain()
    {
        var text = Text();
        var (client, tenant, id) = await DescribedAsync(text);
        using var _ = client;
        await FireAsync(tenant);
        await WaitForAsync(client, id, 6);
        using var written = await client.PutAsJsonAsync(
            Route(id, "description/translations/en"),
            new { text = "By hand" }
        );

        using var deleted = await client.DeleteAsync(Route(id, "description/translations/en"));
        await FireAsync(tenant);

        await WaitForAsync(client, id, 6);
        await Assert.That(Seen(await DescriptionAsync(client, id))).Contains($"en machine EN-US: {text}");
        // It was paid once: the second time it is remembered.
        await Assert.That(app.Translator.AskedOf(text).Count).IsEqualTo(6);
    }

    private static string Text() => $"Gira {Guid.NewGuid():N}";

    private static Uri Route(WidgetId id, string path) => new($"widgets/{id.Value}/{path}", UriKind.Relative);

    private static Task<HttpResponseMessage> DescribeAsync(HttpClient client, WidgetId id, string text, string mode) =>
        client.PutAsJsonAsync(
            Route(id, "description"),
            new
            {
                language = "es",
                text,
                mode,
            }
        );

    private static Task<JsonElement> DescriptionAsync(HttpClient client, WidgetId id) =>
        client.GetFromJsonAsync<JsonElement>(Route(id, "description"));

    private static string[] Seen(JsonElement description) =>
        [
            .. description
                .GetProperty("translations")
                .EnumerateArray()
                .Select(one =>
                    $"{one.GetProperty("language").GetString()} {one.GetProperty("by").GetString()} {one.GetProperty("text").GetString()}"
                ),
        ];

    private static Task WaitForAsync(HttpClient client, WidgetId id, int languages) =>
        FrappeApp.WaitUntilAsync(
            async () => Seen(await DescriptionAsync(client, id)).Length == languages,
            $"the description is in {languages} languages"
        );

    private Task WaitForRequestAsync(TenantId tenant, string text) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM translations.requests WHERE tenant_id = '{tenant}' AND texts::text LIKE '%{text}%'"
                ) == 1,
            "the last change waits"
        );

    private async Task<long> WaitingAsync(TenantId tenant) =>
        await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM translations.requests WHERE tenant_id = '{tenant}'");

    /// <summary>Waits until the widgets have handled every answer there is.</summary>
    private Task WaitForAnswersAsync(TenantId tenant) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM translations.outbox_messages o WHERE tenant_id = '{tenant}' AND subject = 'frappe.translations.texts.translated.v1' AND NOT EXISTS (SELECT 1 FROM widgets.inbox_messages i WHERE i.message_id = o.id::text)"
                ) == 0,
            "every answer is handled"
        );

    /// <summary>Delivers the first alarm that waits, and waits until it is handled.</summary>
    private async Task FireAsync(TenantId tenant)
    {
        var id = Guid.Empty;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                id = await app.ScalarAsOwnerAsync<Guid>(
                    $"SELECT id FROM translations.outbox_messages o WHERE tenant_id = '{tenant}' AND subject = '{Due}' AND published_at IS NOT NULL AND NOT EXISTS (SELECT 1 FROM translations.inbox_messages i WHERE i.message_id = o.id::text) ORDER BY id LIMIT 1"
                );
                return id != Guid.Empty;
            },
            "the stream holds the alarm"
        );
        await app.Broker.DeliverNowAsync("translations", id);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM translations.inbox_messages WHERE message_id = '{id:D}'"
                ) == 1,
            "the alarm is handled"
        );
    }

    private async Task<(HttpClient Client, TenantId Tenant, WidgetId Id)> DescribedAsync(string text)
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var described = await DescribeAsync(client, id, text, "automatic");
        await Assert.That(described.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await WaitForRequestAsync(tenant, text);
        return (client, tenant, id);
    }
}
