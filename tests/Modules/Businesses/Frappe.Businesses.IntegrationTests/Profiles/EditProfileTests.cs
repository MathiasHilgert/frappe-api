using System.Net;
using System.Text.Json;

namespace Frappe.Businesses.IntegrationTests.Profiles;

/// <summary>An owner changes in one call only what they want to change.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class EditProfileTests(BusinessesApp app)
{
    private static readonly string[] OtherTypes = ["bar"];

    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task WhatIsSent_Changes_AndTheRestStays()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var edited = await client.EditAsync(
            business,
            new { phrase = "Mesas llenas", contact = new { instagram = "laesquina" } }
        );

        var profile = await ProfileAsync(client, business);
        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(profile.GetProperty("phrase").GetProperty("text").GetString()).IsEqualTo("Mesas llenas");
        await Assert.That(profile.GetProperty("name").GetString()).IsEqualTo("La Esquina");
        await Assert.That(profile.GetProperty("description").GetProperty("text").GetString()).IsEqualTo("Una casa");
        var contact = profile.GetProperty("contact");
        await Assert.That(contact.GetProperty("phone").GetString()).IsEqualTo("+5491155550000");
        await Assert.That(contact.GetProperty("instagram").GetProperty("user").GetString()).IsEqualTo("laesquina");
    }

    [Test]
    public async Task WhatIsSentEmpty_IsTakenAway()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var one = await client.EditAsync(
            business,
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["phrase"] = null,
                ["contact"] = new Dictionary<string, object?>(StringComparer.Ordinal) { ["phone"] = null },
            }
        );
        var afterOne = await ProfileAsync(client, business);
        using var all = await client.EditAsync(
            business,
            new Dictionary<string, object?>(StringComparer.Ordinal) { ["contact"] = null }
        );
        var afterAll = await ProfileAsync(client, business);

        await Assert.That(afterOne.GetProperty("phrase").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(afterOne.GetProperty("contact").GetProperty("phone").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(afterOne.GetProperty("contact").GetProperty("email").GetString())
            .IsEqualTo("hola@esquina.ar");
        await Assert.That(afterAll.GetProperty("contact").GetProperty("email").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    [Arguments("name")]
    [Arguments("mainType")]
    [Arguments("language")]
    public async Task WhatEveryBusinessHas_IsNotTakenAway(string field)
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var refused = await client.EditAsync(
            business,
            new Dictionary<string, object?>(StringComparer.Ordinal) { [field] = null }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains($"\"{field}\"");
    }

    [Test]
    public async Task FieldThatAProfileDoesNotHave_IsRefused_AndNothingOfTheEditIsMade()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        var before = await ProfileAsync(client, business);
        using var misspelled = await client.EditAsync(
            business,
            new { phrase = "Pan de campo", descripcion = "Desde 1950" }
        );
        using var inside = await client.EditAsync(business, new { contact = new { whatsap = "+5491155550000" } });

        await Assert
            .That((misspelled.StatusCode, inside.StatusCode))
            .IsEqualTo((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest));
        await Assert.That(await misspelled.ProblemAsync()).Contains("\"descripcion\"");
        await Assert.That(await inside.ProblemAsync()).Contains("\"contact.whatsap\"");
        await Assert.That((await ProfileAsync(client, business)).GetRawText()).IsEqualTo(before.GetRawText());
    }

    [Test]
    [Arguments("mainType", "spaceship", "businesses.type.unknown")]
    [Arguments("mainType", "bar", "businesses.type.repeated")]
    [Arguments("language", "tlh", "businesses.profile.unknown_language")]
    public async Task WhatIsNotOnOffer_IsRefused(string field, string value, string code)
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var refused = await client.EditAsync(
            business,
            new Dictionary<string, object?>(StringComparer.Ordinal) { [field] = value }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains(code);
    }

    [Test]
    public async Task EverythingThatIsNotOnOffer_IsToldAtOnce()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var refused = await client.EditAsync(business, new { mainType = "spaceship", language = "tlh" });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("businesses.type.unknown")
            .And.Contains("businesses.profile.unknown_language");
    }

    /// <summary>Whoever opened the form before the other one saved would erase their work.</summary>
    [Test]
    public async Task TwoOwnersAtOnce_NeverEraseEachOther()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var first = await client.EditAsync(business, new { name = "La primera" });

        using var late = await client.ChangeAsync(
            HttpMethod.Patch,
            business,
            "profile",
            new { name = "La segunda" },
            read.Headers.ETag
        );
        using var blind = await client.ChangeAsync(
            HttpMethod.Patch,
            business,
            "profile",
            new { name = "La segunda" },
            seen: null
        );

        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(blind.StatusCode).IsEqualTo(HttpStatusCode.PreconditionRequired);
        await Assert
            .That((await ProfileAsync(client, business)).GetProperty("name").GetString())
            .IsEqualTo("La primera");
    }

    /// <summary>Whoever comes second waits for the first, so there is one answer to expect and not two.</summary>
    [Test]
    public async Task ManyWhoSawTheSame_AreToldThatItChanged_AndOnlyOneIsHeard()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));

        var answers = await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(async number =>
                {
                    using var answer = await client.ChangeAsync(
                        HttpMethod.Patch,
                        business,
                        "profile",
                        new { name = $"La {number}" },
                        read.Headers.ETag
                    );
                    return answer.StatusCode;
                })
        );

        await Assert.That(answers.Count(answer => answer == HttpStatusCode.NoContent)).IsEqualTo(1);
        await Assert.That(answers.Count(answer => answer == HttpStatusCode.PreconditionFailed)).IsEqualTo(7);
    }

    /// <summary>The list reads the card, which repeats what the profile says.</summary>
    [Test]
    public async Task ListOfBusinesses_SaysWhatTheProfileSays()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var edited = await client.EditAsync(business, new { name = "La nueva", mainType = "cafe" });

        var listed = (await client.JsonAsync("v1/businesses")).GetProperty("items")[0];
        await Assert.That(listed.GetProperty("name").GetString()).IsEqualTo("La nueva");
        await Assert.That(listed.GetProperty("mainType").GetProperty("code").GetString()).IsEqualTo("cafe");
    }

    [Test]
    public async Task NewLanguage_IsTheOneTheBusinessSpeaks_WithTheNextRequest()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        await client.JsonAsync($"v1/businesses/{business}");

        using var edited = await client.EditAsync(business, new { language = "en" });

        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await Assert.That(read.Content.Headers.ContentLanguage).Contains("en");
    }

    [Test]
    public async Task Change_IsPublishedAndAudited_AndSavingTheSameIsNot()
    {
        var (client, business) = await OpenAsync();
        using var _ = client;

        using var edited = await client.EditAsync(business, new { name = "La nueva" });
        using var again = await client.EditAsync(business, new { name = "La nueva" });

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var published = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM businesses.outbox_messages WHERE tenant_id = '{business}' AND subject = 'frappe.businesses.business.profile_changed.v1'"
        );
        await Assert.That(published).IsEqualTo(1);
        var audited = await app.ScalarAsAuditorAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries WHERE tenant_id = '{business}' AND action = 'businesses.edit_profile'"
        );
        await Assert.That(audited).IsEqualTo(1);
    }

    [Test]
    [Arguments("closing")]
    [Arguments("suspended")]
    public async Task BusinessThatIsNotOpen_ChangesNothing(string state)
    {
        var (client, business) = await OpenAsync();
        using var _ = client;
        await app.BringToAsync(business, state);

        using var refused = await client.EditAsync(business, new { name = "La nueva" });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task WhoeverDoesNotOwnIt_IsToldThatThereIsNone()
    {
        var (client, business) = await OpenAsync();
        client.Dispose();
        using var other = app.Person(Guid.CreateVersion7());

        using var refused = await other.EditAsync(business, new { name = "Mía" });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task<JsonElement> ProfileAsync(HttpClient client, Guid business) =>
        (await client.JsonAsync($"v1/businesses/{business}")).GetProperty("profile");

    private async Task<(HttpClient Client, Guid Business)> OpenAsync()
    {
        var client = app.Person(_person);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        using var created = await client.CreateAsync(
            new
            {
                name = "La Esquina",
                mainType = "restaurant",
                otherTypes = OtherTypes,
                phrase = "Sobremesas largas",
                description = "Una casa",
                contact = new { phone = "+54 9 11 5555-0000", email = "hola@esquina.ar" },
            }
        );
        return (client, (await created.JsonAsync()).GetProperty("id").GetGuid());
    }
}
