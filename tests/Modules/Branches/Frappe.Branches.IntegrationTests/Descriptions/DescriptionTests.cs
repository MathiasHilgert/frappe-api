using System.Net;
using System.Reflection;
using System.Text.Json;
using Frappe.Branches.Application.Descriptions.KeepTranslations;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Presentation.Descriptions.KeepTranslations;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Descriptions;

/// <summary>
/// What a branch tells of itself is read in every language with nobody asking for it. It runs over real messages; only
/// the provider is a stand-in.
/// </summary>
[ClassDataSource<TranslatingApp>(Shared = SharedType.PerClass)]
public sealed class DescriptionTests(TranslatingApp app)
{
    private const string English = "description/translations/en";
    private const string Settings = "description/translation-settings";

    private static readonly string[] French = ["fr"];
    private static readonly string[] Wifi = ["wifi"];

    private readonly string _told = $"Un patio con parra {Guid.NewGuid():N}";

    /// <summary>While it tells nothing it tells what its business does, and says so.</summary>
    [Test]
    public async Task Description_IsTheOneOfTheBusiness_UntilTheBranchWritesItsOwn()
    {
        var business = await app.NewTenantAsync();
        app.Businesses.Say(business, KnownBusinesses.Usual with { Description = new("Cocina de barrio", "es") });
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var nothing = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}/description"));

        using var written = await client.EditProfileAsync(branch, new { description = _told });
        var own = await ReadInAsync(client, branch, "es");
        using var erased = await client.EditProfileAsync(
            own,
            new Dictionary<string, object?>(StringComparer.Ordinal) { ["description"] = null }
        );
        var back = await ReadInAsync(client, branch, "es");

        await Assert.That(await nothing.ProblemAsync()).Contains("branches.description.missing");
        await Assert.That(Shown(branch)).IsEqualTo(("Cocina de barrio", "es", true));
        await Assert.That(written.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(Shown(own)).IsEqualTo((_told, "es-AR", false));
        await Assert.That(Shown(back)).IsEqualTo(("Cocina de barrio", "es", true));
    }

    /// <summary>
    /// Whoever keeps what they read is told when what it inherits changed, though nobody touched the branch.
    /// </summary>
    [Test]
    public async Task InheritedDescription_ThatChanges_IsAnotherAnswer()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        List<string> tags = [];
        foreach (var told in new[] { "Cocina de barrio", "Cocina de barrio", "Cocina de autor" })
        {
            app.Businesses.Say(business, KnownBusinesses.Usual with { Description = new(told, "es") });
            using var read = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
            tags.Add(read.Headers.ETag!.Tag);
        }

        await Assert.That(tags[1]).IsEqualTo(tags[0]);
        await Assert.That(tags[2]).IsNotEqualTo(tags[0]);
    }

    /// <summary>
    /// The name of a branch may be the one of a person: it does not go to the provider, nor where it is.
    /// </summary>
    [Test]
    public async Task Description_IsTranslatedToEveryLanguage_AndTheProviderIsToldWhatItIs()
    {
        var (client, branch) = await ToldAsync();
        using var _ = client;

        await WaitForAllAsync(client, branch);

        await Assert.That(Shown(await ReadInAsync(client, branch, "fr"))).IsEqualTo(($"FR: {_told}", "fr", false));
        var context = app.Translator.ContextOf(_told)!;
        await Assert
            .That(context)
            .Contains("Texto con el que una sucursal de un negocio gastronómico se presenta a sus clientes")
            .And.Contains("Tipo de sucursal: ")
            .And.DoesNotContain("Lo de Juana");
    }

    [Test]
    public async Task TranslationAPersonWrote_IsNotReplaced_UntilTheyDeleteIt()
    {
        var (client, branch) = await ToldAsync();
        using var _ = client;
        await WaitForAllAsync(client, branch);

        using var written = await ChangeAsync(client, HttpMethod.Put, branch, English, new { text = "A yard" });
        var byHand = await TranslationAsync(client, branch, "en");
        using var deleted = await ChangeAsync(client, HttpMethod.Delete, branch, English);

        await Assert.That(written.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((byHand.Text("text"), byHand.Text("by"))).IsEqualTo(("A yard", "person"));
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await WaitForAsync(client, branch, "en", _told);
    }

    [Test]
    public async Task LanguageTurnedOff_IsReadInTheOriginal_AndNotPaidFor()
    {
        var (client, branch) = await ToldAsync();
        using var _ = client;
        await WaitForAllAsync(client, branch);

        using var off = await ChangeAsync(client, HttpMethod.Put, branch, Settings, new { turnedOff = French });
        var read = await ReadInAsync(client, branch, "fr");
        var changed = $"Una terraza {Guid.NewGuid():N}";
        using var edited = await client.EditProfileAsync(read, new { description = changed });
        await WaitForAsync(client, branch, "de", changed);
        await WaitForAsync(client, branch, "pt-BR", changed);

        await Assert.That(off.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(Shown(read)).IsEqualTo((_told, "es-AR", false));
        await Assert.That(app.Translator.AskedOf(changed)).DoesNotContain("FR");
    }

    /// <summary>
    /// Asking for it again would pay for nothing, and taking it away tells whoever translates to stop.
    /// </summary>
    [Test]
    public async Task Translations_AreAskedWhenItChanges_AndWithdrawnWhenItGoes()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();

        await EditAsync(new { description = _told });
        var asked = await AskedAsync();
        await EditAsync(new { language = "es-AR", tags = Wifi });
        await EditAsync(new { description = _told });
        var again = await AskedAsync();
        using var deleted = await client.ChangeAsync(
            HttpMethod.Delete,
            await client.JsonAsync($"branches/{branch.Id()}")
        );
        deleted.EnsureSuccessStatusCode();

        await Assert.That((asked, again, await AskedAsync())).IsEqualTo((1L, 1L, 2L));

        async Task EditAsync(object changes)
        {
            var now = await client.JsonAsync($"branches/{branch.Id()}");
            using var edited = await client.EditProfileAsync(now, changes);
            edited.EnsureSuccessStatusCode();
        }

        Task<long> AskedAsync() =>
            app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject LIKE '%texts.translate%'"
            );
    }

    /// <summary>The answers find nothing to be of, and are not sent again and again.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task WhatWasTakenAwayWhileItWasTranslated_StaysAway(bool isDeleted)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        TaskCompletionSource<HttpStatusCode> taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Translator.Meanwhile(_told, async () =>
        {
            var now = await client.JsonAsync($"branches/{branch.Id()}");
            Dictionary<string, object?> nothing = new(StringComparer.Ordinal) { ["description"] = null };
            using var gone = isDeleted
                ? await client.ChangeAsync(HttpMethod.Delete, now)
                : await client.EditProfileAsync(now, nothing);
            taken.SetResult(gone.StatusCode);
        });
        using var told = await client.EditProfileAsync(branch, new { description = _told });

        await Assert.That(await taken.Task.WaitAsync(TimeSpan.FromSeconds(20))).IsEqualTo(HttpStatusCode.NoContent);
        await FrappeApp.WaitUntilAsync(async () => await UnhandledAsync(business) == 0, "every answer is handled");
        using var missing = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}/description"));
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>One that comes later than all that is of nobody, and its message is done with.</summary>
    [Test]
    public async Task AnswerThatComesTooLate_IsTakenAsHandled()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var silent = await client.NewAsync();
        var handled = typeof(KeepTranslationsSubscriber)
            .GetCustomAttributes<AlreadyHandledAttribute>()
            .Select(one => one.Code);

        var toSilent = await KeepAsync(new(silent.Id()));
        var toNobody = await KeepAsync(BranchId.New());

        await Assert.That(new[] { toSilent, toNobody }).IsEquivalentTo(handled);

        async Task<string> KeepAsync(BranchId branch)
        {
            var kept = await app.SystemFor(business).SendAsync<KeepTranslations, Result>(new(branch, []));
            return kept.Value!.Error.Code;
        }
    }

    [Test]
    [Arguments("translations/es-AR", "{\"text\":\"Otra\"}", "platform.translated_text.same_language")]
    [Arguments("translations/tlh", "{\"text\":\"Otra\"}", "branches.description.unread_language")]
    [Arguments("translations/en", "{\"text\":\" \"}", "branches.description.blank")]
    [Arguments("translation-settings", "{\"turnedOff\":null}", "platform.request.field_required")]
    [Arguments("translation-settings", "{\"turnedOff\":[\"tlh\"]}", "branches.description.unread_language")]
    public async Task WhatMakesNoSense_IsRefused(string path, string body, string code)
    {
        var (client, branch) = await ToldAsync();
        using var _ = client;

        using var refused = await ChangeAsync(
            client,
            HttpMethod.Put,
            branch,
            $"description/{path}",
            JsonSerializer.Deserialize<JsonElement>(body)
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains(code);
    }

    [Test]
    public async Task ListLongerThanThereAreLanguages_IsOneMistake()
    {
        var (client, branch) = await ToldAsync();
        using var _ = client;

        using var refused = await ChangeAsync(
            client,
            HttpMethod.Put,
            branch,
            Settings,
            new { turnedOff = Enumerable.Repeat("xx-nope", 101) }
        );

        var mistake = (await refused.JsonAsync()).GetProperty("errors").EnumerateArray().Single();
        await Assert
            .That((mistake.Text("field"), mistake.Text("code")))
            .IsEqualTo(("turnedOff", "branches.description.too_many_languages"));
    }

    private static (string Text, string Language, bool IsInherited) Shown(JsonElement branch)
    {
        var description = branch.GetProperty("profile").GetProperty("description");
        return (
            description.Text("text"),
            description.Text("language"),
            description.GetProperty("isInherited").GetBoolean()
        );
    }

    /// <summary>A branch, for whoever reads that language.</summary>
    private static async Task<JsonElement> ReadInAsync(HttpClient client, JsonElement branch, string language)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, BranchSteps.At($"branches/{branch.Id()}"));
        request.Headers.AcceptLanguage.ParseAdd(language);
        using var response = await client.SendAsync(request);
        return await response.JsonAsync();
    }

    /// <summary>As somebody who has just read it: a machine may have written a language meanwhile.</summary>
    private static async Task<HttpResponseMessage> ChangeAsync(
        HttpClient client,
        HttpMethod method,
        JsonElement branch,
        string path,
        object? body = null
    )
    {
        var now = await client.JsonAsync($"branches/{branch.Id()}");
        return await client.ActAsync(
            method,
            now,
            path,
            body,
            now.GetProperty("profile").GetProperty("version").GetInt64()
        );
    }

    private static async Task<JsonElement> TranslationAsync(HttpClient client, JsonElement branch, string language) =>
        (await client.JsonAsync($"branches/{branch.Id()}/description"))
            .GetProperty("translations")
            .EnumerateArray()
            .Single(one => one.GetProperty("language").ValueEquals(language));

    private static Task WaitForAsync(HttpClient client, JsonElement branch, string language, string said) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                (await TranslationAsync(client, branch, language))
                    .GetProperty("text")
                    .GetString()
                    ?.EndsWith(said, StringComparison.Ordinal) == true,
            $"it is in '{language}'"
        );

    /// <summary>Until every language is there: each one that arrives is a new version of its profile.</summary>
    private async Task WaitForAllAsync(HttpClient client, JsonElement branch)
    {
        foreach (var language in new[] { "de", "en", "fr", "it", "pt", "pt-BR" })
            await WaitForAsync(client, branch, language, _told);
    }

    private Task<long> UnhandledAsync(TenantId business) =>
        app.ScalarAsOwnerAsync<long>(
            $"""
            SELECT count(*) FROM translations.outbox_messages AS answer
            WHERE tenant_id = '{business}' AND subject = 'frappe.translations.texts.translated.v1'
              AND NOT EXISTS (
                  SELECT 1 FROM branches.inbox_messages AS handled WHERE handled.message_id = answer.id::text)
            """
        );

    private async Task<(HttpClient Client, JsonElement Branch)> ToldAsync()
    {
        var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync("Lo de Juana");
        using var told = await client.EditProfileAsync(branch, new { description = _told });
        told.EnsureSuccessStatusCode();
        return (client, await client.JsonAsync($"branches/{branch.Id()}"));
    }
}
