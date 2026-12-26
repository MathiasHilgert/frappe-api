using System.Net;
using System.Text.Json;
using Frappe.Translations.Contracts;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The button that translates now, end to end: the module that has the text asks the one that translates and keeps what it
/// gets. The languages of the tests are written as the provider calls them.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class TranslateNowTests(WidgetsApp app)
{
    private static readonly string[] Everything = ["DE", "EN-US", "FR", "IT", "PT-BR", "PT-PT"];

    [Test]
    public async Task Button_TranslatesToEveryLanguage_KeepsItAsAMachines_AndAnswersIt()
    {
        var text = Text();
        var (client, id) = await DescribedAsync(text);
        using var _ = client;

        using var response = await PressAsync(client, id);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        var kept = await DescriptionAsync(client, id);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(app.Translator.AskedOf(text)).IsEquivalentTo(Everything);
        await Assert.That(answer.GetProperty("failed").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(answer.GetProperty("translations").GetRawText())
            .IsEqualTo(kept.GetProperty("translations").GetRawText());
        await Assert
            .That(Seen(kept))
            .IsEquivalentTo([
                $"de machine DE: {text}",
                $"en machine EN-US: {text}",
                $"fr machine FR: {text}",
                $"it machine IT: {text}",
                $"pt machine PT-PT: {text}",
                $"pt-BR machine PT-BR: {text}",
            ]);
    }

    [Test]
    public async Task WhatAPersonWrote_IsNeitherReplacedNorPaidFor()
    {
        var text = Text();
        var (client, id) = await DescribedAsync(text);
        using var _ = client;
        using var written = await client.PutAsJsonAsync(
            Route(id, "description/translations/en"),
            new { text = "By hand" }
        );

        using var first = await PressAsync(client, id);
        using var second = await PressAsync(client, id);

        await Assert.That(Seen(await DescriptionAsync(client, id))).Contains("en person By hand");
        await Assert.That(app.Translator.AskedOf(text)).IsEquivalentTo(["DE", "FR", "IT", "PT-BR", "PT-PT"]);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task LanguageThatFails_IsSaid_AndAskingAgainPaysOnlyForThatOne()
    {
        var text = Text();
        var (client, id) = await DescribedAsync(text);
        using var _ = client;
        app.Translator.Down("DE", text);

        using var first = await PressAsync(client, id);
        var answer = await first.Content.ReadFromJsonAsync<JsonElement>();
        app.Translator.Up("DE", text);
        using var second = await PressAsync(client, id);

        await Assert
            .That(answer.GetProperty("failed").GetRawText())
            .IsEqualTo($$"""[{"language":"de","reason":"{{LanguageTranslation.Unavailable}}"}]""");
        await Assert.That(answer.GetProperty("translations").GetArrayLength()).IsEqualTo(5);
        await Assert.That(Seen(await DescriptionAsync(client, id))).Contains($"de machine DE: {text}");
        await Assert.That(app.Translator.AskedOf(text)).IsEquivalentTo(["DE", .. Everything]);
    }

    [Test]
    public async Task TextThatChangesMeanwhile_IsNotGivenTheTranslationOfTheOldOne()
    {
        var text = Text();
        var (client, id) = await DescribedAsync(text);
        using var _ = client;
        app.Translator.Meanwhile(text, async () =>
        {
            using var changed = await DescribeAsync(client, id, "Another", "automatic");
        });

        using var response = await PressAsync(client, id);

        var kept = await DescriptionAsync(client, id);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(kept.GetProperty("text").GetString()).IsEqualTo("Another");
        await Assert.That(Seen(kept)).IsEmpty();
    }

    [Test]
    [Arguments("manual", HttpStatusCode.OK, 6)]
    [Arguments("original", HttpStatusCode.Conflict, 0)]
    public async Task TextByHand_IsTranslatedWhenAskedFor_AndAnOriginalOneIsNotPaidFor(
        string mode,
        HttpStatusCode status,
        int paid
    )
    {
        var text = Text();
        var (client, id) = await DescribedAsync(text, mode);
        using var _ = client;

        using var response = await PressAsync(client, id);

        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert.That(app.Translator.AskedOf(text).Count).IsEqualTo(paid);
    }

    /// <summary>A text no other test has: what one paid for would be remembered for the next.</summary>
    private static string Text() => $"Gira {Guid.NewGuid():N}";

    private static Uri Route(WidgetId id, string path) => new($"widgets/{id.Value}/{path}", UriKind.Relative);

    private static Task<HttpResponseMessage> PressAsync(HttpClient client, WidgetId id) =>
        client.PostAsync(Route(id, "description/translations"), content: null);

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

    private async Task<(HttpClient Client, WidgetId Id)> DescribedAsync(string text, string mode = "automatic")
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var described = await DescribeAsync(client, id, text, mode);
        await Assert.That(described.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        return (client, id);
    }
}
