using System.Net;
using System.Text.Json;

namespace Frappe.Businesses.IntegrationTests.Businesses;

/// <summary>A business is born whole, once, and for whoever created it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class CreateBusinessTests(BusinessesApp app)
{
    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task Business_IsAnsweredWhole_AsItIsReadAfterwards()
    {
        using var client = app.Person(_person);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-AR");

        using var created = await client.CreateAsync(
            new
            {
                name = " La Esquina ",
                mainType = "restaurant",
                otherTypes = (string[])["bar", "cafe"],
                language = "es",
                phrase = "Sobremesas largas",
                description = "Cocina de barrio.\nDesde 1998.",
                contact = new
                {
                    phone = "+54 9 11 5555-0000",
                    email = "hola@laesquina.com",
                    website = "laesquina.com",
                    instagram = "@laesquina",
                },
            }
        );
        var body = await created.JsonAsync();
        using var read = await client.GetAsync(created.Headers.Location);

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(created.Headers.Location!.OriginalString)
            .IsEqualTo($"/v1/businesses/{body.GetProperty("id").GetGuid()}");
        await Assert.That((await read.JsonAsync()).ToString()).IsEqualTo(body.ToString());
        await Assert.That(read.Headers.ETag).IsEqualTo(created.Headers.ETag);
        await Assert.That(read.Headers.ETag).IsNotNull();
        await Assert.That(body.GetProperty("state").GetString()).IsEqualTo("open");
        await Assert.That(body.GetProperty("role").GetString()).IsEqualTo("primaryOwner");
        await Assert
            .That(body.GetProperty("permissions").EnumerateArray().Select(one => one.GetString()!))
            .Contains("businesses.business.view");
        var profile = body.GetProperty("profile");
        await Assert.That(profile.GetProperty("name").GetString()).IsEqualTo("La Esquina");
        await Assert
            .That(
                profile.GetProperty("otherTypes").EnumerateArray().Select(one => one.GetProperty("code").GetString()!)
            )
            .IsEquivalentTo(["bar", "cafe"]);
        await Assert.That(profile.GetProperty("phrase").GetProperty("language").GetString()).IsEqualTo("es");
        var contact = profile.GetProperty("contact");
        await Assert.That(contact.GetProperty("phone").GetString()).IsEqualTo("+5491155550000");
        await Assert.That(contact.GetProperty("website").GetString()).IsEqualTo("https://laesquina.com");
        await Assert
            .That(contact.GetProperty("instagram").GetProperty("url").GetString())
            .IsEqualTo("https://instagram.com/laesquina");
    }

    [Test]
    public async Task RequestWhoseAnswerWasLost_FindsItsBusiness_AndCreatesNoOther()
    {
        using var client = app.Person(_person);
        var key = Guid.CreateVersion7();
        using var first = await client.CreateAsync(BusinessSteps.Named("Noche"), key);

        using var again = await client.CreateAsync(BusinessSteps.Named("Noche"), key);

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await IdOfAsync(again)).IsEqualTo(await IdOfAsync(first));
        await Assert.That(await BusinessesAsync()).IsEqualTo(1);
    }

    /// <summary>
    /// Whoever asks for no language is answered in the one of the business, also by the request it is born in: before there
    /// was one, nobody could look it up.
    /// </summary>
    [Test]
    [Arguments(null, "es")]
    [Arguments("pt-BR", "pt-BR")]
    public async Task BusinessOfAnotherLanguage_IsAnsweredTheSame_WhenItIsCreated_Repeated_AndRead(
        string? asked,
        string answered
    )
    {
        using var client = app.Person(_person);
        if (asked is not null)
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(asked);

        var body = new
        {
            name = "Noche",
            mainType = "restaurant",
            language = "es",
        };
        var key = Guid.CreateVersion7();

        using var created = await client.CreateAsync(body, key);
        using var again = await client.CreateAsync(body, key);
        using var read = await client.GetAsync(created.Headers.Location);

        var said = await created.JsonAsync();
        await Assert.That(created.Content.Headers.ContentLanguage).IsEquivalentTo([answered]);
        await Assert.That(again.Content.Headers.ContentLanguage).IsEquivalentTo([answered]);
        await Assert.That((await again.JsonAsync()).ToString()).IsEqualTo(said.ToString());
        await Assert.That((await read.JsonAsync()).ToString()).IsEqualTo(said.ToString());
    }

    [Test]
    public async Task KeyOfAnotherRequest_IsRefused_AndTheSameKeyOfAnotherPerson_IsNot()
    {
        using var client = app.Person(_person);
        using var other = app.Person(Guid.CreateVersion7());
        var key = Guid.CreateVersion7();
        using var first = await client.CreateAsync(BusinessSteps.Named("Noche"), key);

        using var different = await client.CreateAsync(BusinessSteps.Named("Día"), key);
        using var theirs = await other.CreateAsync(BusinessSteps.Named("Noche"), key);

        await Assert.That(different.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(theirs.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await IdOfAsync(theirs)).IsNotEqualTo(await IdOfAsync(first));
    }

    [Test]
    public async Task SixFirstClicksAtOnce_MakeOneBusiness()
    {
        using var client = app.Person(_person);
        var key = Guid.CreateVersion7();

        var clicks = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => client.CreateAsync(BusinessSteps.Named("Noche"), key))
        );

        var created = clicks.Where(click => click.StatusCode == HttpStatusCode.Created).ToList();
        await Assert.That(created).IsNotEmpty();
        await Assert.That(clicks.Except(created).All(click => click.StatusCode == HttpStatusCode.Conflict)).IsTrue();
        await Assert.That((await Task.WhenAll(created.Select(IdOfAsync))).Distinct()).Count().IsEqualTo(1);
        await Assert.That(await BusinessesAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task LastPlace_IsTakenOnce_AndOneThatWasArchivedLeavesItsOwn()
    {
        using var client = app.Person(_person);
        var first = await app.NewBusinessAsync(_person);
        for (var made = 1; made < 9; made++)
            await app.NewBusinessAsync(_person);

        var both = await Task.WhenAll(
            client.CreateAsync(BusinessSteps.Named("Décimo")),
            client.CreateAsync(BusinessSteps.Named("Undécimo"))
        );
        await app.BringToAsync(first, "closing");
        using var whileItCloses = await client.CreateAsync(BusinessSteps.Named("Otro"));
        await app.BringToAsync(first, "archived");
        using var afterwards = await client.CreateAsync(BusinessSteps.Named("Otro"));

        await Assert
            .That(both.Select(one => one.StatusCode))
            .IsEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        await Assert
            .That(await whileItCloses.ProblemAsync())
            .Contains("businesses.business.limit_reached")
            .And.Contains("creates no more");
        await Assert.That(afterwards.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task WhoeverHasAHigherLimit_CreatesUpToIt()
    {
        using var client = app.Person(_person);
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO businesses.creation_limits
                (person_id, raised_to, version, created_at, created_by, modified_at, modified_by)
            VALUES ('{_person}', 11, 1, now(), 'test', now(), 'test')
            """
        );
        for (var made = 0; made < 11; made++)
            await app.NewBusinessAsync(_person);

        using var refused = await client.CreateAsync(BusinessSteps.Named("Doce"));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await refused.ProblemAsync()).Contains("11");
    }

    [Test]
    public async Task WhatIsWrong_IsToldByItsField()
    {
        using var client = app.Person(_person);

        using var malformed = await client.CreateAsync(
            new
            {
                name = "La\u202EEsquina",
                mainType = "restaurant",
                otherTypes = (string[])["bar", "bar"],
                contact = new { phone = "4555-0000", instagram = "https://instagram.com/laesquina" },
            }
        );
        using var unknown = await client.CreateAsync(
            new
            {
                name = "Noche",
                mainType = "spaceship",
                otherTypes = (string[])["bar", "submarine"],
            }
        );
        using var language = await client.CreateAsync(
            new
            {
                name = "Noche",
                mainType = "spaceship",
                language = "tlh",
            }
        );

        await Assert.That(malformed.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(FieldsOf(await malformed.JsonAsync()))
            .IsEquivalentTo(["name", "otherTypes", "contact.phone", "contact.instagram"]);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(FieldsOf(await unknown.JsonAsync())).IsEquivalentTo(["mainType", "otherTypes[1]"]);
        await Assert.That(language.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(FieldsOf(await language.JsonAsync())).IsEquivalentTo(["mainType", "language"]);
        await Assert.That(await BusinessesAsync()).IsEqualTo(0);
    }

    [Test]
    public async Task BusinessWithoutALanguage_WritesInTheOneOfWhoeverCreatesIt()
    {
        using var client = app.Person(_person);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");

        using var response = await client.CreateAsync(BusinessSteps.Named("Noche"));

        var profile = (await response.JsonAsync()).GetProperty("profile");
        await Assert.That(profile.GetProperty("language").GetString()).IsEqualTo("es");
    }

    /// <summary>A body of a megabyte would be answered with one of forty.</summary>
    [Test]
    public async Task ListThatIsTooLong_IsOneMistake_AndIsNotLookedInto()
    {
        using var client = app.Person(_person);

        using var refused = await client.CreateAsync(
            new
            {
                name = "Noche",
                mainType = "bar",
                otherTypes = Enumerable.Repeat(string.Empty, 5_000),
            }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(FieldsOf(await refused.JsonAsync())).IsEquivalentTo(["otherTypes"]);
    }

    [Test]
    public async Task WhatIsRecorded_AndWhatIsTold_IsOfThatBusiness()
    {
        var business = await app.NewBusinessAsync(_person);

        var recorded = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(DISTINCT concat_ws('|', action, actor_id, tenant_id), ',')
            FROM platform.audit_entries WHERE tenant_id = '{business}'
            """
        );
        var told = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(payload::text, '') FROM businesses.outbox_messages WHERE tenant_id = '{business}'"
        );

        await Assert.That(recorded).IsEqualTo($"businesses.create_business|{_person}|{business}");
        await Assert.That(told!).Contains(_person.ToString("D"));
    }

    [Test]
    public async Task WhatCannotBeSavedWhole_IsNotSavedAtAll()
    {
        await app.ExecuteAsOwnerAsync(
            """
            CREATE OR REPLACE FUNCTION businesses.refuse_cursed() RETURNS trigger LANGUAGE plpgsql AS
            $$ BEGIN RAISE EXCEPTION 'cursed'; END $$;
            CREATE OR REPLACE TRIGGER cursed BEFORE INSERT ON businesses.profiles
            FOR EACH ROW WHEN (NEW.name = 'Cursed') EXECUTE FUNCTION businesses.refuse_cursed();
            """
        );
        using var client = app.Person(_person);

        using var response = await client.CreateAsync(BusinessSteps.Named("Cursed"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT (SELECT count(*) FROM businesses.businesses WHERE primary_owner_id = '{_person}')
                         + (SELECT count(*) FROM businesses.owners WHERE person_id = '{_person}')
                         + (SELECT count(*) FROM businesses.cards WHERE name = 'Cursed')
                         + (SELECT count(*) FROM businesses.creation_requests WHERE person_id = '{_person}')
                    """
                )
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task WhoeverIsNotSignedIn_CreatesNothing()
    {
        using var client = app.Http();

        using var response = await client.CreateAsync(BusinessSteps.Named("Noche"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static IEnumerable<string> FieldsOf(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("field").GetString()!);

    private static async Task<Guid> IdOfAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("id").GetGuid();

    private Task<long> BusinessesAsync() =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM businesses.businesses WHERE primary_owner_id = '{_person}'"
        );
}
