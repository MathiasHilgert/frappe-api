using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>Breakfast, lunch and the rest, over HTTP: they inform, inside the hours of the branch.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class MomentTests(BranchesApp app)
{
    [Test]
    public async Task Moments_AreReadAsTheyWereSent_AndToldOnEachDayCutToItsHours()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var day = branch.Today().AddDays(3);

        using var set = await client.PutAsync(branch, "hours", With(Lunch("12:00", "13:00"), Dinner("20:00", "00:30")));
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var date = await client.PutAsync(
            read,
            $"special-dates/{day:yyyy-MM-dd}",
            new { hours = BranchSteps.Day("10:00-12:30"), services = new { delivery = new { kind = "closed" } } }
        );
        var usual = await MomentsAsync(client, branch, day.AddDays(1));
        var cut = await MomentsAsync(client, branch, day);

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var moments = read.GetProperty("schedule").GetProperty("hours").GetProperty("moments");
        await Assert
            .That(
                JsonNode.DeepEquals(
                    JsonNode.Parse(moments.GetRawText()),
                    new JsonArray(Lunch("12:00", "13:00"), Dinner("20:00", "00:30"))
                )
            )
            .IsTrue();
        await Assert.That(date.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(usual)
            .IsEqualTo(
                $"lunch {day.AddDays(1):yyyy-MM-dd}T12:00 13:00, dinner {day.AddDays(1):yyyy-MM-dd}T20:00 00:30"
            );
        await Assert.That(cut).IsEqualTo($"lunch {day:yyyy-MM-dd}T12:00 12:30");
    }

    /// <summary>Sending the week again without them takes them away: it is always whole.</summary>
    [Test]
    public async Task HoursWithNoMoments_HaveNone()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", With(Lunch("12:00", "13:00")));
        set.EnsureSuccessStatusCode();
        using var again = await client.PutAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            "hours",
            BranchSteps.Palermo()
        );
        again.EnsureSuccessStatusCode();

        var hours = (await client.JsonAsync($"branches/{branch.Id()}")).GetProperty("schedule").GetProperty("hours");

        await Assert.That(hours.GetProperty("moments").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    [Arguments(
        "hours",
        """[{"moment":"lunch","days":["monday"],"hours":{"from":"13:00","to":"14:00"}}]""",
        "branches.schedule.moment_outside"
    )]
    [Arguments(
        "hours",
        """[{"moment":"supper","days":["monday"],"hours":{"from":"12:00","to":"13:00"}}]""",
        "branches.moment.unknown"
    )]
    [Arguments(
        "hours",
        """[{"moment":"lunch","days":[],"hours":{"from":"12:00","to":"13:00"}}]""",
        "branches.schedule.moment_has_no_days"
    )]
    [Arguments("hours", """[{"moment":"lunch","hours":{"from":"12:00","to":"13:00"}}]""", "moments[0].days")]
    [Arguments(
        "hours",
        """[{"moment":"lunch","days":["monday, tuesday"],"hours":{"from":"12:00","to":"13:00"}}]""",
        "moments[0].days"
    )]
    [Arguments("hours", """[{"moment":"lunch","days":["monday"]}]""", "moments[0].hours")]
    [Arguments("hours", """[null]""", "moments[0]")]
    [Arguments(
        "hours",
        """[{"moment":"lunch","days":["monday"],"hours":{"from":"12:00","to":"13:00"}},{"moment":"lunch","days":["monday"],"hours":{"from":"09:00","to":"10:00"}}]""",
        "branches.schedule.moment_repeated"
    )]
    [Arguments(
        "next-hours",
        """[{"moment":"supper","days":["monday"],"hours":{"from":"12:00","to":"13:00"}}]""",
        "branches.moment.unknown"
    )]
    [Arguments(
        "periods",
        """[{"moment":"lunch","days":["monday"],"hours":{"from":"12:00","to":"13:00"}}]""",
        "branches.schedule.moments_not_expected"
    )]
    public async Task MomentThatCannotBe_IsRefused(string where, string moments, string says)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var hours = BranchSteps.Palermo();
        hours["moments"] = JsonNode.Parse(moments);
        var (first, last) = ($"{branch.Today().AddDays(5):yyyy-MM-dd}", $"{branch.Today().AddDays(12):yyyy-MM-dd}");
        var (path, body) = where switch
        {
            "next-hours" => (where, new JsonObject { ["from"] = first, ["hours"] = hours }),
            "periods" => (
                $"periods/{Guid.CreateVersion7()}",
                new JsonObject
                {
                    ["firstDay"] = first,
                    ["lastDay"] = last,
                    ["hours"] = hours,
                }
            ),
            _ => (where, hours),
        };

        using var refused = await client.PutAsync(branch, path, body);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains(says);
    }

    /// <summary>One that is on no list any more stays with whoever had it.</summary>
    [Test]
    public async Task MomentNobodyChoosesAnyMore_StaysWithWhoeverHadIt()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", With(Lunch("12:00", "13:00")));
        set.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.schedules SET week = replace(week::text, 'lunch', 'elevenses')::jsonb WHERE id = '{branch.Id()}'"
        );
        var kept = Lunch("11:00", "12:00");
        kept["moment"] = "elevenses";

        using var again = await client.PutAsync(await client.JsonAsync($"branches/{branch.Id()}"), "hours", With(kept));

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>What was kept before there were moments is read as it was.</summary>
    [Test]
    public async Task HoursKeptWithoutMoments_AreRead()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        set.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.schedules SET week = week - 'moments' WHERE id = '{branch.Id()}'"
        );

        var hours = (await client.JsonAsync($"branches/{branch.Id()}")).GetProperty("schedule").GetProperty("hours");

        await Assert.That(hours.GetProperty("moments").GetArrayLength()).IsEqualTo(0);
    }

    private static JsonObject With(params JsonNode[] moments)
    {
        var hours = BranchSteps.Palermo();
        hours["moments"] = new JsonArray(moments);
        return hours;
    }

    private static JsonObject Lunch(string from, string to) => Every("lunch", from, to);

    private static JsonObject Dinner(string from, string to) => Every("dinner", from, to);

    private static JsonObject Every(string moment, string from, string to) =>
        new()
        {
            ["moment"] = moment,
            ["days"] = new JsonArray([.. BranchSteps.Days.Select(day => (JsonNode)day)]),
            ["hours"] = new JsonObject { ["from"] = from, ["to"] = to },
        };

    /// <summary>The moments of the day of work of an instant.</summary>
    private static async Task<string> MomentsAsync(HttpClient client, JsonElement branch, DateOnly day)
    {
        var asked = await client.JsonAsync($"branches/{branch.Id()}/opening?at={day:yyyy-MM-dd}T10:00");
        return string.Join(
            ", ",
            asked
                .GetProperty("opening")
                .GetProperty("moments")
                .EnumerateArray()
                .Select(one => $"{one.Text("moment")} {one.Text("from")[..16]} {one.Text("to")[11..16]}")
        );
    }
}
