using System.Net;
using System.Text.Json;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A text a business writes in its language, and what people make of it in others.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class DescriptionTests(WidgetsApp app)
{
    [Test]
    public async Task Description_IsReadInTheLanguageOfTheReader()
    {
        var (client, id) = await DescribedAsync("Entrada de la casa");
        using var _ = client;

        using var written = await TranslateAsync(client, id, "en", "House starter");

        await Assert.That(written.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await LabelAsync(client, id, "en-GB")).IsEqualTo("House starter");
        await Assert.That(await LabelAsync(client, id, "es-AR")).IsEqualTo("Entrada de la casa");
    }

    [Test]
    public async Task Reader_GetsWhatABusinessWroteInTheirLanguage_ThoughTheSystemDoesNotSpeakIt()
    {
        var (client, id) = await DescribedAsync("Entrada de la casa");
        using var _ = client;
        using var english = await TranslateAsync(client, id, "en", "House starter");
        using var portuguese = await TranslateAsync(client, id, "pt", "Entrada da casa");

        using var label = await AskAsync(client, Route(id, "label"), "pt-BR, en;q=0.5");
        using var french = await AskAsync(client, Route(id, "label"), "fr");
        using var error = await AskAsync(client, Route(WidgetId.New(), "label"), "pt-BR, en;q=0.5");

        await Assert.That(await DescriptionOfAsync(label)).IsEqualTo("Entrada da casa");
        await Assert.That(label.Content.Headers.ContentLanguage).IsEquivalentTo(["pt"]);
        // Nobody translated it to French: what was written says more than a language nobody asked for.
        await Assert.That(await DescriptionOfAsync(french)).IsEqualTo("Entrada de la casa");
        await Assert.That(french.Content.Headers.ContentLanguage).IsEquivalentTo(["es"]);
        await Assert.That(error.Content.Headers.ContentLanguage).IsEquivalentTo(["en"]);
    }

    [Test]
    public async Task ChangeOfTheOriginal_KeepsWhatAPersonTranslated_AndSaysItIsOutdated()
    {
        var (client, id) = await DescribedAsync("Entrada");
        using var _ = client;
        using var written = await TranslateAsync(client, id, "en", "Starter");
        var before = await DescriptionAsync(client, id);

        using var changed = await DescribeAsync(client, id, "Entrada de la casa", "automatic");
        var after = await DescriptionAsync(client, id);

        await Assert
            .That(before.GetProperty("translations").GetRawText())
            .IsEqualTo("""[{"language":"en","text":"Starter","by":"person","isOutdated":false}]""");
        await Assert.That(after.GetProperty("text").GetString()).IsEqualTo("Entrada de la casa");
        await Assert
            .That(after.GetProperty("translations").GetRawText())
            .IsEqualTo("""[{"language":"en","text":"Starter","by":"person","isOutdated":true}]""");
    }

    [Test]
    public async Task OriginalText_IsReadTheSameInEveryLanguage_AndLosesNothingByIt()
    {
        var (client, id) = await DescribedAsync("Le Petit Paris");
        using var _ = client;
        using var written = await TranslateAsync(client, id, "en", "Little Paris");

        using var original = await DescribeAsync(client, id, "Le Petit Paris", "original");
        var whileOriginal = await LabelAsync(client, id, "en");
        using var automatic = await DescribeAsync(client, id, "Le Petit Paris", "automatic");

        await Assert.That(whileOriginal).IsEqualTo("Le Petit Paris");
        await Assert.That(await LabelAsync(client, id, "en")).IsEqualTo("Little Paris");
    }

    [Test]
    public async Task DeletedTranslation_IsReadAsTheOriginalAgain()
    {
        var (client, id) = await DescribedAsync("Entrada");
        using var _ = client;
        using var written = await TranslateAsync(client, id, "en", "Starter");
        await LabelAsync(client, id, "en");

        using var deleted = await client.DeleteAsync(Route(id, "description/translations/en"));

        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await LabelAsync(client, id, "en")).IsEqualTo("Entrada");
    }

    [Test]
    public async Task Description_WithEverythingWrong_IsRefusedFieldByField()
    {
        var (client, id) = await DescribedAsync("Entrada");
        using var _ = client;

        using var refused = await client.PutAsJsonAsync(
            Route(id, "description"),
            new
            {
                language = "es_AR",
                text = " ",
                mode = "sometimes",
            }
        );
        using var translation = await TranslateAsync(client, id, "e", " ");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await ErrorsAsync(refused))
            .IsEquivalentTo([
                $"language={Locale.InvalidCode}",
                $"text={TranslatableText.BlankCode}",
                "mode=platform.request.unknown_value",
            ]);
        await Assert
            .That(await ErrorsAsync(translation))
            .IsEquivalentTo([$"language={Locale.InvalidCode}", $"text={TranslatableText.BlankCode}"]);
    }

    [Test]
    public async Task WidgetNobodyDescribed_HasNothingToReadNorToTranslate()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var read = await client.GetAsync(Route(id, "description"));
        using var translated = await TranslateAsync(client, id, "en", "Starter");

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await read.Content.ReadAsStringAsync()).Contains(WidgetErrors.NoDescriptionCode);
        await Assert.That(translated.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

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

    private static Task<HttpResponseMessage> TranslateAsync(
        HttpClient client,
        WidgetId id,
        string language,
        string text
    ) => client.PutAsJsonAsync(Route(id, $"description/translations/{language}"), new { text });

    private static async Task<JsonElement> DescriptionAsync(HttpClient client, WidgetId id) =>
        await client.GetFromJsonAsync<JsonElement>(Route(id, "description"));

    private static async Task<string?> LabelAsync(HttpClient client, WidgetId id, string language)
    {
        using var response = await AskAsync(client, Route(id, "label"), language);
        return await DescriptionOfAsync(response);
    }

    private static async Task<HttpResponseMessage> AskAsync(HttpClient client, Uri route, string accepted)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("Accept-Language", accepted);
        return await client.SendAsync(request);
    }

    private static async Task<string?> DescriptionOfAsync(HttpResponseMessage response)
    {
        var label = await response.Content.ReadFromJsonAsync<JsonElement>();
        return label.GetProperty("description").GetString();
    }

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return
        [
            .. problem
                .GetProperty("errors")
                .EnumerateArray()
                .Select(error => $"{error.GetProperty("field").GetString()}={error.GetProperty("code").GetString()}"),
        ];
    }

    private async Task<(HttpClient Client, WidgetId Id)> DescribedAsync(string text)
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var described = await DescribeAsync(client, id, text, "automatic");
        await Assert.That(described.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        return (client, id);
    }
}
