using System.Net;
using System.Text.Json;
using Frappe.Identity.IntegrationTests.Legal;
using Frappe.Identity.IntegrationTests.Passwords;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;

namespace Frappe.Identity.IntegrationTests.Profile;

/// <summary>What a person knows and changes of themselves, and what they have to accept.</summary>
[ClassDataSource<LegalApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(LegalApp))]
public sealed class ProfileTests(LegalApp app)
{
    [Test]
    public async Task Person_ReadsWhoTheyAre()
    {
        var person = await SignedUpAsync("es-AR");

        var profile = await ReadAsync(person);

        await Assert.That(profile.GetProperty("id").GetGuid()).IsEqualTo(person.Id);
        await Assert.That(profile.GetProperty("givenName").GetString()).IsEqualTo("Martina");
        await Assert.That(profile.GetProperty("familyName").GetString()).IsEqualTo("Gómez");
        await Assert.That(profile.GetProperty("email").GetString()).IsEqualTo(person.Email);
        await Assert.That(profile.GetProperty("locale").GetString()).IsEqualTo("es-AR");
        await Assert.That(profile.GetProperty("pendingDocuments").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task Change_TouchesOnlyWhatIsSent_AndMailsGoInTheNewLanguage()
    {
        var person = await SignedUpAsync("es-AR");

        using var changed = await ChangeAsync(
            person,
            new
            {
                givenName = "Tina",
                familyName = string.Empty,
                locale = "en",
            }
        );
        var profile = await ReadAsync(person);
        using var password = await person.Client.ChangePasswordAsync();
        var mail = (await app.MailsAsync(person.Email, count: 2))[0];
        using var nothing = await ChangeAsync(person, new { });

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(profile.GetProperty("givenName").GetString()).IsEqualTo("Tina");
        await Assert.That(profile.GetProperty("familyName").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(profile.GetProperty("email").GetString()).IsEqualTo(person.Email);
        await Assert.That(mail.Text).StartsWith("Your password changed");
        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ChangeOfAnOldVersion_IsRefused()
    {
        var person = await SignedUpAsync();
        using var read = await person.Client.GetAsync(RegistrationSteps.At("v1/me"));
        var version = read.Headers.ETag!.Tag;

        using var first = await ChangeAsync(person, new { givenName = "Tina" }, version);
        using var second = await ChangeAsync(person, new { givenName = "Marta" }, version);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That((await ReadAsync(person)).GetProperty("givenName").GetString()).IsEqualTo("Tina");
    }

    [Test]
    public async Task OldVersion_IsRefused_ThoughNothingWouldChange()
    {
        var person = await SignedUpAsync();
        using var read = await person.Client.GetAsync(RegistrationSteps.At("v1/me"));
        using var first = await ChangeAsync(person, new { givenName = "Tina" });

        using var nothing = await ChangeAsync(person, new { }, read.Headers.ETag!.Tag);
        using var same = await ChangeAsync(person, new { givenName = "Tina" }, read.Headers.ETag!.Tag);
        using var current = await ChangeAsync(person, new { }, "\"2\"");

        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(same.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(current.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task NewVersionOfADocument_ChangesTheETag_AndNotWhatMayBeEdited()
    {
        var person = await SignedUpAsync();
        using var before = await person.Client.GetAsync(RegistrationSteps.At("v1/me"));
        using var same = await person.Client.GetAsync(RegistrationSteps.At("v1/me"));

        await PublishAsync($"v-{Guid.NewGuid():N}"[..20]);
        using var after = await person.Client.GetAsync(RegistrationSteps.At("v1/me"));
        using var changed = await ChangeAsync(person, new { givenName = "Tina" }, before.Headers.ETag!.Tag);

        await Assert.That(same.Headers.ETag!.Tag).IsEqualTo(before.Headers.ETag!.Tag);
        await Assert.That(after.Headers.ETag!.Tag).IsNotEqualTo(before.Headers.ETag!.Tag);
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task WhatIsNotANameNorALanguage_IsNamed()
    {
        var person = await SignedUpAsync();

        using var refused = await ChangeAsync(
            person,
            new
            {
                givenName = " ",
                familyName = "a@b",
                locale = "español",
            }
        );
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                problem.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("field").GetString()!)
            )
            .IsEquivalentTo(["givenName", "familyName", "locale"]);
    }

    [Test]
    [Arguments("xx-nope")]
    [Arguments("es-ZZ")]
    [Arguments("ja")]
    public async Task LanguageThePlatformDoesNotHave_IsRefused_AndChangesNothing(string locale)
    {
        var person = await SignedUpAsync("es-AR");

        using var refused = await ChangeAsync(person, new { givenName = "Tina", locale });
        var error = (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors")[0];
        var profile = await ReadAsync(person);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(error.GetProperty("field").GetString()).IsEqualTo("locale");
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo("identity.account.unknown_language");
        await Assert.That(profile.GetProperty("locale").GetString()).IsEqualTo("es-AR");
        await Assert.That(profile.GetProperty("givenName").GetString()).IsEqualTo("Martina");
    }

    [Test]
    [Arguments("es-CO")]
    [Arguments("fr")]
    public async Task LanguageOfAnotherCountry_OrOneOnlyBusinessesWriteIn_MayBeChosen(string locale)
    {
        var person = await SignedUpAsync("es-AR");

        using var changed = await ChangeAsync(person, new { locale });

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await ReadAsync(person)).GetProperty("locale").GetString()).IsEqualTo(locale);
    }

    [Test]
    public async Task NewVersion_IsPendingUntilTheyAcceptIt_AndBlocksNothing()
    {
        var person = await SignedUpAsync();
        var version = $"v-{Guid.NewGuid():N}"[..20];
        await PublishAsync(version);

        var pending = (await ReadAsync(person)).GetProperty("pendingDocuments");
        await Assert.That(pending.GetRawText()).IsEqualTo($$"""[{"document":"terms","version":"{{version}}"}]""");
        await Assert.That(await person.Client.IsSignedInAsync()).IsTrue();

        using var outdated = await AcceptAsync(person, "0");
        using var accepted = await AcceptAsync(person, version);
        using var again = await AcceptAsync(person, version);

        await Assert.That(await outdated.CodeOfProblemAsync()).IsEqualTo("identity.legal_document.outdated");
        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((await ReadAsync(person)).GetProperty("pendingDocuments").GetArrayLength()).IsEqualTo(0);
    }

    /// <summary>Two documents written in one word are none, and never the second one.</summary>
    [Test]
    public async Task TwoDocumentsAtOnce_AreRefused()
    {
        var person = await SignedUpAsync();

        using var refused = await AcceptAsync(person, "0", "terms, privacy");

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.Content.ReadAsStringAsync())
            .Contains("identity.legal_document.unknown")
            .And.Contains("\"field\":\"document\"");
    }

    [Test]
    public async Task NobodySignedIn_ReadsAndChangesNothing()
    {
        using var client = app.Http();

        using var read = await client.GetAsync(RegistrationSteps.At("v1/me"));
        using var changed = await client.PatchAsJsonAsync(RegistrationSteps.At("v1/me"), new { givenName = "Eva" });

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task<JsonElement> ReadAsync(SessionSteps.Person person) =>
        await person.Client.GetFromJsonAsync<JsonElement>(RegistrationSteps.At("v1/me"));

    private static async Task<HttpResponseMessage> ChangeAsync(
        SessionSteps.Person person,
        object change,
        string? version = null
    )
    {
        using HttpRequestMessage request = new(HttpMethod.Patch, RegistrationSteps.At("v1/me"));
        request.Content = JsonContent.Create(change);
        if (version is not null)
            request.Headers.TryAddWithoutValidation("If-Match", version);

        return await person.Client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> AcceptAsync(
        SessionSteps.Person person,
        string version,
        string document = "terms"
    ) => person.Client.PostAsJsonAsync(RegistrationSteps.At("v1/me/legal-acceptances"), new { document, version });

    private Task PublishAsync(string version) =>
        app.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO identity.legal_documents (kind, version, text, published_at)
            VALUES ('terms', '{{version}}', '{"en":"New"}', now())
            """
        );

    /// <summary>Other tests of this database publish versions: a person accepts the ones in force.</summary>
    private async Task<SessionSteps.Person> SignedUpAsync(string language = "en")
    {
        await app.ExecuteAsOwnerAsync("DELETE FROM identity.legal_documents WHERE version <> '0'");
        return await app.SignedUpAsync(language: language);
    }
}
