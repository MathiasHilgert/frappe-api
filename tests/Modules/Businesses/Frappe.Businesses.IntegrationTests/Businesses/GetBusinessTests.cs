using System.Net;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Businesses;

/// <summary>Who enters a business, and in which moment of its life.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class GetBusinessTests(BusinessesApp app)
{
    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task WhoeverDoesNotOwnIt_IsToldTheSameAsOfOneThatDoesNotExist()
    {
        var business = await app.NewBusinessAsync(_person);
        using var other = app.Person(Guid.CreateVersion7());

        using var refused = await other.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var none = await other.GetAsync(BusinessSteps.At($"v1/businesses/{Guid.CreateVersion7()}"));

        await Assert.That(refused.StatusCode).IsEqualTo(none.StatusCode);
        await Assert.That(refused.IsSuccessStatusCode).IsFalse();
        await Assert.That(CodeOf(await refused.JsonAsync())).IsEqualTo(CodeOf(await none.JsonAsync()));
    }

    /// <summary>
    /// The alert compares the reads that failed with these: without them, one that failed would wake somebody up. It
    /// listens to the whole process, where every other test reads who owns a business, so it runs alone.
    /// </summary>
    [Test]
    [NotInParallel]
    public async Task ReadOfWhoOwnsIt_IsCountedAsAnswered()
    {
        var business = await app.NewBusinessAsync(_person);
        using var owner = app.Person(_person);
        using MetricRecorder reads = new("frappe.businesses.ownership.reads", everywhere: true);

        using var entered = await owner.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));

        await Assert.That(entered.IsSuccessStatusCode).IsTrue();
        await Assert
            .That(reads.Measurements.Select(read => read.Labels["frappe.businesses.ownership.answered"]))
            .Contains(bool.TrueString);
    }

    /// <summary>The language of the answer would say that there is one, and what it speaks.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task WhoeverMayNotKnowIt_ReadsTheSameWords_WhetherItExistsOrNot(bool hasSession)
    {
        var business = await app.NewBusinessAsync(_person, language: "es");
        using var other = hasSession ? app.Person(Guid.CreateVersion7()) : app.Http();

        using var refused = await other.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        using var none = await other.GetAsync(BusinessSteps.At($"v1/businesses/{Guid.CreateVersion7()}"));

        await Assert.That(refused.StatusCode).IsEqualTo(none.StatusCode);
        await Assert.That(refused.Content.Headers.ContentLanguage).IsEquivalentTo(none.Content.Headers.ContentLanguage);
        await Assert.That(WordsOf(await refused.JsonAsync())).IsEqualTo(WordsOf(await none.JsonAsync()));
    }

    /// <summary>The system does not speak French, and whoever writes in it is read in it.</summary>
    [Test]
    [Arguments("fr")]
    [Arguments("es")]
    public async Task WhoeverNamesNoLanguage_ReadsTheOneTheBusinessWritesIn(string language)
    {
        var business = await app.NewBusinessAsync(_person, language: language);
        using var client = app.Person(_person);

        using var shown = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));

        await Assert.That(shown.Content.Headers.ContentLanguage).IsEquivalentTo([language]);
    }

    [Test]
    [Arguments("closing", HttpStatusCode.OK)]
    [Arguments("suspended", HttpStatusCode.OK)]
    [Arguments("archived", HttpStatusCode.NotFound)]
    [Arguments("erased", HttpStatusCode.NotFound)]
    public async Task BusinessThatIsNotOpen_IsLookedAt_WhileItCanComeBack(string state, HttpStatusCode expected)
    {
        var business = await app.NewBusinessAsync(_person);
        using var client = app.Person(_person);
        using var open = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await app.BringToAsync(business, state);

        using var response = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));

        await Assert.That(response.StatusCode).IsEqualTo(expected);
        if (expected == HttpStatusCode.OK)
        {
            await Assert.That((await response.JsonAsync()).GetProperty("state").GetString()).IsEqualTo(state);
            await Assert.That(response.Headers.ETag).IsNotEqualTo(open.Headers.ETag);
        }
    }

    [Test]
    public async Task WhoeverStopsOwningIt_IsOutWithTheNextRequest()
    {
        var business = await app.NewBusinessAsync(_person);
        var partner = Guid.CreateVersion7();
        await app.ExecuteAsOwnerAsync(
            $"INSERT INTO businesses.owners (business_id, person_id, since) VALUES ('{business}', '{partner}', now())"
        );
        using var client = app.Person(partner);
        var seen = await client.JsonAsync($"v1/businesses/{business}");
        await app.ExecuteAsOwnerAsync($"DELETE FROM businesses.owners WHERE person_id = '{partner}'");

        using var afterwards = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));

        await Assert.That(seen.GetProperty("role").GetString()).IsEqualTo("owner");
        await Assert.That(afterwards.IsSuccessStatusCode).IsFalse();
    }

    [Test]
    public async Task Profile_IsReadByNobodyFromAnotherBusiness_NorFromNone()
    {
        const string count = "SELECT count(*) FROM businesses.profiles";
        var mine = await app.NewBusinessAsync(_person);
        var other = await app.NewBusinessAsync(_person);

        await Assert.That(await app.ScalarAsRuntimeAsync<long>(new(mine), $"{count} WHERE id = '{mine}'")).IsEqualTo(1);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(new(mine), count)).IsEqualTo(1);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(new(mine), $"{count} WHERE id = '{other}'"))
            .IsEqualTo(0);
        await Assert.That(await app.ScalarAsRuntimeAsync<long>(tenant: null, count)).IsEqualTo(0);
    }

    [Test]
    public async Task TypeThatIsNoLongerOffered_KeepsItsName_ForWhoeverHasIt()
    {
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO businesses.business_types (id, name, description, position, is_retired)
            VALUES ('tea_house', '{"en": "Tea house"}', '{"en": "Tea."}', 900, true)
            ON CONFLICT DO NOTHING
            """
        );
        var business = await app.NewBusinessAsync(_person);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.profiles SET main_type = 'tea_house' WHERE id = '{business}'"
        );
        using var client = app.Person(_person);

        var read = await client.JsonAsync($"v1/businesses/{business}");

        await Assert
            .That(read.GetProperty("profile").GetProperty("mainType").GetProperty("name").GetString())
            .IsEqualTo("Tea house");
    }

    private static string WordsOf(System.Text.Json.JsonElement problem) =>
        $"{problem.GetProperty("title")} {problem.GetProperty("detail")} {problem.GetProperty("code")}";

    private static string? CodeOf(System.Text.Json.JsonElement problem) => problem.GetProperty("code").GetString();
}
