using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>A new branch that starts as another one of the business is.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class CopyTests(BranchesApp app)
{
    private const string Cordoba = "AR-14014010";

    private static readonly string[] Tags = ["wifi"];
    private static readonly string[] Pickup = ["pickup"];

    /// <summary>
    /// What it is like comes; who it is, where it is, how it is reached and what happened to it do not.
    /// </summary>
    [Test]
    public async Task Copy_TakesHowItWorks_AndNothingOfWhatIsOnlyOfTheOther()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var other = await client.WorkingAsync();
        using var edited = await client.EditAsync(other, new { offers = Pickup });
        edited.EnsureSuccessStatusCode();
        using var told = await client.EditProfileAsync(
            other,
            new
            {
                tags = Tags,
                description = "Un patio con parra",
                contact = new { phone = "+5491155557777" },
            }
        );
        told.EnsureSuccessStatusCode();
        using var date = await client.PutAsync(
            await ReadAsync(client, other),
            $"special-dates/{other.Today().AddDays(3):yyyy-MM-dd}",
            new { hours = new { kind = "closed" } }
        );
        date.EnsureSuccessStatusCode();

        using var created = await CopyAsync(client, "Nueva Córdoba", other.Id());
        var copy = await created.JsonAsync();

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(
                (
                    copy.Text("name"),
                    copy.Text("type"),
                    copy.Text("state"),
                    copy.Line("offers"),
                    copy.GetProperty("profile").Line("tags")
                )
            )
            .IsEqualTo(("Nueva Córdoba", "dining_room", "inPreparation", "pickup", "wifi"));
        await Assert.That(copy.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(copy.GetProperty("profile").GetProperty("description").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(copy.GetProperty("profile").GetProperty("contact").GetRawText()).DoesNotContain("55557777");
        var schedule = copy.GetProperty("schedule");
        await Assert
            .That(
                JsonNode.DeepEquals(
                    JsonNode.Parse(schedule.GetProperty("hours").GetRawText()),
                    JsonNode.Parse(
                        (await ReadAsync(client, other)).GetProperty("schedule").GetProperty("hours").GetRawText()
                    )
                )
            )
            .IsTrue();
        await Assert.That(schedule.GetProperty("specialDates").GetArrayLength()).IsEqualTo(0);
    }

    /// <summary>It may be a home: whoever copies it is not made to remember that.</summary>
    [Test]
    public async Task CopyOfOneThatHidesItsAddress_HidesItsOwn()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var other = await client.NewAsync();
        using var hidden = await client.DeleteAsync(BranchSteps.At($"branches/{other.Id()}/address-publication"));
        hidden.EnsureSuccessStatusCode();

        using var ofHidden = await CopyAsync(client, "Escondida", other.Id());
        using var ofPublic = await CopyAsync(client, "A la vista", (await client.NewAsync("Otra")).Id());

        await Assert.That((await ofHidden.JsonAsync()).GetProperty("isAddressPublic").GetBoolean()).IsFalse();
        await Assert.That((await ofPublic.JsonAsync()).GetProperty("isAddressPublic").GetBoolean()).IsTrue();
    }

    /// <summary>Nobody chooses that type any more, and one that has it is copied as it is.</summary>
    [Test]
    public async Task CopyOfOneOfARetiredType_KeepsIt()
    {
        const string Retired = "no_longer_offered";
        await app.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO branches.branch_types
            SELECT (jsonb_populate_record(type, '{"id": "{{Retired}}", "is_retired": true}')).*
            FROM branches.branch_types AS type WHERE id = 'stand'
            """
        );
        using var client = app.Owner(await app.NewTenantAsync());
        var other = await client.NewAsync();
        await app.ExecuteAsOwnerAsync($"UPDATE branches.branches SET type = '{Retired}' WHERE id = '{other.Id()}'");

        using var chosen = await client.CreateAsync("Otra", Retired);
        using var copied = await CopyAsync(client, "Copia", other.Id());

        await Assert.That(await chosen.ProblemAsync()).Contains("branches.type.unknown");
        await Assert.That((await copied.JsonAsync()).Text("type")).IsEqualTo(Retired);
    }

    /// <summary>One of another business is as one there never was.</summary>
    [Test]
    public async Task BranchThatIsNotOfTheBusiness_IsNotCopied()
    {
        using var stranger = app.Owner(await app.NewTenantAsync());
        var foreign = await stranger.NewAsync();
        using var client = app.Owner(await app.NewTenantAsync());

        using var theirs = await CopyAsync(client, "Nueva Córdoba", foreign.Id());
        using var none = await CopyAsync(client, "Nueva Córdoba", Guid.CreateVersion7());

        foreach (var refused in new[] { theirs, none })
        {
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert
                .That(await refused.ProblemAsync())
                .Contains("copyFrom")
                .And.Contains("branches.branch.copied_not_found");
        }
    }

    /// <summary>It is copied whole or not at all: whoever deletes it meanwhile leaves no half of it.</summary>
    [Test]
    public async Task BranchThatIsBeingDeleted_IsCopiedWhole_OrIsNotThere()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        for (var round = 0; round < 12; round++)
            await CopyWhileItIsDeletedAsync(client, round);
    }

    [Test]
    public async Task TypeAndCopy_AreNotSaidTogether_NorLeftOutTogether()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var other = await client.NewAsync();

        using var both = await client.PostOnceAsync(
            "branches",
            new
            {
                name = "Otra",
                type = "dining_room",
                locality = Cordoba,
                copyFrom = other.Id(),
            }
        );
        using var neither = await client.PostOnceAsync("branches", new { name = "Otra", locality = Cordoba });

        await Assert.That(await both.ProblemAsync()).Contains("branches.branch.type_or_copy");
        await Assert.That(await neither.ProblemAsync()).Contains("branches.branch.type_or_copy");
    }

    private static async Task CopyWhileItIsDeletedAsync(HttpClient client, int round)
    {
        var other = await client.NewAsync($"Otra {round}");
        var copies = Enumerable.Range(0, 3).Select(copy => CopyAsync(client, $"Copia {round} {copy}", other.Id()));
        var answers = await Task.WhenAll([client.ChangeAsync(HttpMethod.Delete, other), .. copies]);

        await Assert.That(answers[0].StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        foreach (var answer in answers[1..])
        {
            if (answer.StatusCode is HttpStatusCode.Created)
                await client.DeleteNowAsync(await answer.JsonAsync());
            else
                await Assert.That(await answer.ProblemAsync()).Contains("branches.branch.copied_not_found");
        }

        foreach (var answer in answers)
            answer.Dispose();
    }

    private static Task<HttpResponseMessage> CopyAsync(HttpClient client, string name, Guid copyFrom) =>
        client.PostOnceAsync(
            "branches",
            new
            {
                name,
                locality = Cordoba,
                copyFrom,
            }
        );

    private static Task<JsonElement> ReadAsync(HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");
}
