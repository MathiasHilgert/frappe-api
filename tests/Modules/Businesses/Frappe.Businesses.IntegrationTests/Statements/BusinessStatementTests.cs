using System.Text.Json;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Businesses.IntegrationTests.Statements;

/// <summary>What each route asks the database is a number that a test holds, and what it asks goes through an index.</summary>
[ClassDataSource<CrowdedApp>(Shared = SharedType.PerClass)]
public sealed class BusinessStatementTests(CrowdedApp app)
{
    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task Creating_AsksNoMoreThanItSays()
    {
        using var client = app.Person(_person);
        await client.JsonAsync("v1/business-types");
        await app.NewBusinessAsync(_person);
        using var recorder = new StatementRecorder();

        using var response = await client.CreateAsync(BusinessSteps.Named("Noche"));

        // Whether it was made before, the turn of the person, what they have by then, and the save.
        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(4);
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Reading_BringsTheWholeBusinessAtOnce()
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var recorder = new StatementRecorder();

        await client.JsonAsync($"v1/businesses/{business}");

        // Whether they may enter was asked before, by the platform, on a connection of its own.
        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    /// <summary>
    /// Another module asks in the middle of its own work, so each answer is one read more of that work.
    /// </summary>
    [Test]
    public async Task Facade_AnswersEachQuestion_WithOneRead()
    {
        var business = await app.NewBusinessAsync(_person);
        using var recorder = new StatementRecorder();

        var facts = await app.AskAsync(business, (facade, token) => facade.GetAsync(token));
        var owners = await app.AskAsync(business, (facade, token) => facade.ListOwnersAsync(token));
        var logo = await app.AskAsync(business, (facade, token) => facade.GetMailLogoAsync(token));

        await Assert.That(facts.IsSuccess && owners.IsSuccess && logo.IsSuccess).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(3);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    [Test]
    public async Task Listing_ReadsOnce_WhateverThereIs()
    {
        for (var made = 0; made < 3; made++)
            await app.NewBusinessAsync(_person);

        using var client = app.Person(_person);
        var first = await client.JsonAsync("v1/businesses?limit=1");
        using var recorder = new StatementRecorder();

        await client.JsonAsync($"v1/businesses?limit=1&cursor={first.GetProperty("nextCursor").GetString()}");

        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    [Test]
    [Arguments("name", "La nueva")]
    [Arguments("phrase", "Sobremesas largas")]
    public async Task Editing_ReadsTheProfile_AndSavesItOnce(string field, string value)
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var recorder = new StatementRecorder();

        using var edited = await client.ChangeAsync(
            HttpMethod.Patch,
            business,
            "profile",
            new Dictionary<string, string>(StringComparer.Ordinal) { [field] = value },
            read.Headers.ETag
        );

        // A text also brings the names of the types, to say what kind of business it is of.
        await Assert.That(edited.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(field is "phrase" ? 3 : 2);
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => statement.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    /// <summary>Choosing one only sends a message; taking away the one that is seen looks for the one of the mails too.</summary>
    [Test]
    public async Task Logo_IsChosenAndTakenAway_WithTheProfile()
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);

        var chosen = await StatementsOfAsync(client, business, new { pictureId = Guid.CreateVersion7() });
        await app.LogoAsync(client, business);
        var none = await StatementsOfAsync(client, business, logo: null);

        await Assert.That((chosen.Count, none.Count)).IsEqualTo((2, 3));
        await AssertIsIndexedAsync(
            none.Where(statement => statement.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Text_IsReadWithItsTranslations_AtOnce()
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var edited = await client.EditAsync(business, new { phrase = "Sobremesas largas" });
        using var recorder = new StatementRecorder();

        await client.JsonAsync($"v1/businesses/{business}/profile/phrase");

        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
        await AssertIsIndexedAsync(recorder.Statements);
    }

    [Test]
    public async Task CreatingWithTexts_AsksOnceMore_ForWhatItsTypesAreCalled()
    {
        using var client = app.Person(_person);
        await client.JsonAsync("v1/business-types");
        await app.NewBusinessAsync(_person);
        using var recorder = new StatementRecorder();

        using var response = await client.CreateAsync(
            new
            {
                name = "Noche",
                mainType = "restaurant",
                phrase = "Sobremesas largas",
                description = "Una casa",
            }
        );

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(5);
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
    }

    /// <summary>The profile, what its types are called when there is something to translate, and the save.</summary>
    [Test]
    [Arguments("PUT", "translations/fr", "{\"text\":\"Longs repas\"}", 3)]
    [Arguments("DELETE", "translations/fr", null, 3)]
    [Arguments("PUT", "translation-settings", "{\"turnedOff\":[\"de\"]}", 3)]
    public async Task ChangingALanguage_ReadsTheProfile_AndSavesItOnce(
        string verb,
        string path,
        string? body,
        int asked
    )
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var edited = await client.EditAsync(business, new { phrase = "Sobremesas largas" });
        if (body is null)
            using (
                await client.ChangeAsync(
                    HttpMethod.Put,
                    business,
                    $"profile/phrase/{path}",
                    new { text = "Longs repas" }
                )
            ) { }

        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var recorder = new StatementRecorder();

        using var changed = await client.ChangeAsync(
            new HttpMethod(verb),
            business,
            $"profile/phrase/{path}",
            body is null ? null : JsonSerializer.Deserialize<JsonElement>(body),
            read.Headers.ETag
        );

        await Assert.That(changed.IsSuccessStatusCode).IsTrue();
        await Assert.That(recorder.Statements).Count().IsEqualTo(asked);
        await AssertIsIndexedAsync(
            recorder.Statements.Where(statement => statement.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Types_AreReadOnce_AndThenFromTheCache()
    {
        using var client = app.Http();
        await client.JsonAsync("v1/business-types");
        using var recorder = new StatementRecorder();

        await client.JsonAsync("v1/business-types");

        await Assert.That(recorder.Statements).IsEmpty();
    }

    /// <summary>What the platform asks outside of any unit of work, which no recorder hears.</summary>
    [Test]
    [Arguments(OwnerAuthorizer.Find, "business person")]
    [Arguments(BusinessDirectory.Exists, "business")]
    [Arguments(BusinessDirectory.IsActive, "business")]
    [Arguments(BusinessDirectory.ListActive, "business limit")]
    [Arguments(BusinessDirectory.ListKept, "business limit")]
    public async Task WhatThePlatformAsks_GoesThroughAnIndex(string sql, string values)
    {
        NpgsqlParameter[] parameters =
        [
            .. values
                .Split(' ')
                .Select(value => new NpgsqlParameter { Value = value is "limit" ? 100 : Guid.CreateVersion7() }),
        ];

        await AssertIsIndexedAsync([new("businesses", sql, parameters)]);
    }

    /// <summary>What an edit of the logo asks, without the reading that comes before.</summary>
    private static async Task<IReadOnlyList<Statement>> StatementsOfAsync(
        HttpClient client,
        Guid business,
        object? logo
    )
    {
        using var read = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var recorder = new StatementRecorder();
        using var edited = await client.ChangeAsync(
            HttpMethod.Patch,
            business,
            "profile",
            new { logo },
            read.Headers.ETag
        );
        edited.EnsureSuccessStatusCode();
        return recorder.Statements;
    }

    private async Task AssertIsIndexedAsync(IEnumerable<Statement> statements)
    {
        TenantId tenant = new(Guid.CreateVersion7());
        foreach (var statement in statements)
        {
            var reads = await app.ReadsOfAsync(tenant, statement);
            await Assert.That(reads).IsNotEmpty();
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
        }
    }
}
