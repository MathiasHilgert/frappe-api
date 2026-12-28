using System.Net;
using System.Text.Json;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Profiles;

/// <summary>
/// What a business writes is read in every language with nobody asking for it, and its owners see, correct and turn off
/// each language of each text. It runs over real messages; only the provider is a stand-in.
/// </summary>
[ClassDataSource<TranslatingApp>(Shared = SharedType.PerClass)]
public sealed class ProfileTranslationTests(TranslatingApp app)
{
    private const string Settings = "profile/phrase/translation-settings";
    private const string English = "profile/phrase/translations/en";

    private static readonly string[] French = ["fr"];
    private static readonly string[] BothTexts = ["phrase", "description"];
    private static readonly string[] OtherLanguages = ["de", "en", "fr", "it", "pt", "pt-BR"];
    private static readonly string[] OtherTypes = ["bar"];

    private readonly string _phrase = $"Sobremesas {Guid.NewGuid():N}";
    private readonly string _description = $"Una casa {Guid.NewGuid():N}";

    [Test]
    public async Task BothTexts_AreTranslatedToEveryLanguage_FromTheMomentTheBusinessIsBorn()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        // Fourteen answers for one profile: each waits for its turn, and none is lost.
        foreach (var text in BothTexts)
        {
            foreach (var language in OtherLanguages)
                await WaitForAsync(client, business, text, language, text is "phrase" ? _phrase : _description);
        }

        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var profile = (await client.JsonAsync($"v1/businesses/{business}")).GetProperty("profile");
        await Assert.That(profile.GetProperty("phrase").GetProperty("text").GetString()).IsEqualTo($"FR: {_phrase}");
        await Assert.That(profile.GetProperty("phrase").GetProperty("language").GetString()).IsEqualTo("fr");
    }

    [Test]
    public async Task LanguageTurnedOffInOneText_IsReadInTheOriginal_AndComesBackWithWhatItHad()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        await WaitForAsync(client, business, "phrase", "fr", _phrase);
        await WaitForAsync(client, business, "description", "fr", _description);

        using var off = await client.ChangeAsync(HttpMethod.Put, business, Settings, new { turnedOff = French });
        var turned = await TranslationAsync(client, business, "phrase", "fr");
        var other = await TranslationAsync(client, business, "description", "fr");
        using var on = await client.ChangeAsync(
            HttpMethod.Put,
            business,
            Settings,
            new { turnedOff = Array.Empty<string>() }
        );
        var back = await TranslationAsync(client, business, "phrase", "fr");

        await Assert.That(off.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(turned.GetProperty("isTurnedOff").GetBoolean()).IsTrue();
        await Assert.That(other.GetProperty("isTurnedOff").GetBoolean()).IsFalse();
        await Assert.That(back.GetProperty("isTurnedOff").GetBoolean()).IsFalse();
        await Assert.That(back.GetProperty("text").GetString()).IsEqualTo($"FR: {_phrase}");
    }

    [Test]
    public async Task LanguageTurnedOff_IsNotPaidFor_WhenTheTextChanges()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        using var off = await client.ChangeAsync(HttpMethod.Put, business, Settings, new { turnedOff = French });

        var changed = $"Mesas {Guid.NewGuid():N}";
        using var edited = await client.EditAsync(business, new { phrase = changed });

        await WaitForAsync(client, business, "phrase", "de", changed);
        await WaitForAsync(client, business, "phrase", "pt-BR", changed);
        await Assert.That(app.Translator.AskedOf(changed)).DoesNotContain("FR");
    }

    [Test]
    public async Task TranslationAPersonWrote_IsNotReplaced_UntilTheyDeleteIt()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        await WaitForAsync(client, business, "phrase", "en", _phrase);

        using var written = await client.ChangeAsync(HttpMethod.Put, business, English, new { text = "Long dinners" });
        var byHand = await TranslationAsync(client, business, "phrase", "en");
        using var deleted = await client.ChangeAsync(HttpMethod.Delete, business, English);

        await Assert.That(byHand.GetProperty("by").GetString()).IsEqualTo("person");
        await Assert.That(byHand.GetProperty("text").GetString()).IsEqualTo("Long dinners");
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await WaitForAsync(client, business, "phrase", "en", _phrase);
    }

    /// <summary>The answer finds nothing to be of, and is not sent again and again.</summary>
    [Test]
    public async Task TextTakenAwayWhileItWasTranslated_StaysAway()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        TaskCompletionSource<HttpStatusCode> taken = new();
        app.Translator.Meanwhile(_phrase, async () =>
        {
            using var edited = await client.EditAsync(
                business,
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["phrase"] = null }
            );
            taken.SetResult(edited.StatusCode);
        });

        await Assert.That(await taken.Task.WaitAsync(TimeSpan.FromSeconds(20))).IsEqualTo(HttpStatusCode.NoContent);
        foreach (var language in OtherLanguages)
            await WaitForAsync(client, business, "description", language, _description);

        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT count(*) FROM translations.outbox_messages AS answer
                    WHERE tenant_id = '{business}' AND subject = 'frappe.translations.texts.translated.v1'
                      AND NOT EXISTS (
                          SELECT 1 FROM businesses.inbox_messages AS handled WHERE handled.message_id = answer.id::text)
                    """
                ) == 0,
            "every answer is handled"
        );

        using var missing = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}/profile/phrase"));
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("phrase/translations/es", "{\"text\":\"Otra\"}", "platform.translated_text.same_language")]
    [Arguments("phrase/translations/tlh", "{\"text\":\"Otra\"}", "businesses.profile.unknown_language")]
    [Arguments("phrase/translations/en", "{\"text\":\" \"}", "businesses.phrase.blank")]
    [Arguments("phrase/translation-settings", "{\"turnedOff\":[\"es\"]}", "platform.translated_text.same_language")]
    [Arguments("phrase/translation-settings", "{\"turnedOff\":null}", "platform.request.field_required")]
    [Arguments("phrase/translation-settings", "{\"turnedOff\":[null]}", "platform.locale")]
    [Arguments("phrase/translation-settings", "{\"turnedOff\":[\"tlh\"]}", "businesses.profile.unknown_language")]
    public async Task WhatMakesNoSense_IsRefused(string path, string body, string code)
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var refused = await client.ChangeAsync(
            HttpMethod.Put,
            business,
            $"profile/{path}",
            JsonSerializer.Deserialize<JsonElement>(body)
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains(code);
    }

    [Test]
    [Arguments("profile/motto")]
    [Arguments("profile/phrase")]
    public async Task TextThereIsNot_IsNotFound(string path)
    {
        var person = Guid.CreateVersion7();
        var business = await app.NewBusinessAsync(person);
        using var client = app.Person(person);

        using var missing = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}/{path}"));

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>The name of a business may be the one of a person: it does not go to the provider.</summary>
    [Test]
    public async Task Provider_IsToldWhatTheTextIs_InItsLanguage_AndNotWhoseItIs()
    {
        var opened = await OpenAsync();
        using var _ = opened.Client;

        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(app.Translator.ContextOf(_phrase) is not null),
            "it is asked"
        );

        var context = app.Translator.ContextOf(_phrase)!;
        await Assert.That(context).Contains("Frase corta que un negocio gastronómico muestra debajo de su nombre");
        await Assert.That(context).Contains("Tipo de negocio: Restaurante, Bar");
        await Assert.That(context).DoesNotContain("La Esquina");
    }

    private static async Task<JsonElement> TranslationAsync(
        HttpClient client,
        Guid business,
        string text,
        string language
    ) =>
        (await client.JsonAsync($"v1/businesses/{business}/profile/{text}"))
            .GetProperty("translations")
            .EnumerateArray()
            .Single(one => one.GetProperty("language").ValueEquals(language));

    private static Task WaitForAsync(HttpClient client, Guid business, string text, string language, string said) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                (await TranslationAsync(client, business, text, language))
                    .GetProperty("text")
                    .GetString()
                    ?.EndsWith(said, StringComparison.Ordinal) == true,
            $"the {text} is in '{language}'"
        );

    private async Task<(HttpClient Client, Guid Business)> OpenAsync()
    {
        var client = app.Person(Guid.CreateVersion7());
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        using var created = await client.CreateAsync(
            new
            {
                name = "La Esquina",
                mainType = "restaurant",
                otherTypes = OtherTypes,
                phrase = _phrase,
                description = _description,
            }
        );
        return (client, (await created.JsonAsync()).GetProperty("id").GetGuid());
    }
}
