using System.Net;
using System.Text.Json;
using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Branches.IntegrationTests.Stops;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// A branch has the holidays of its city since the moment that it works there. There is one of the whole country in
/// five days, and one of Salta in six.
/// </summary>
[ClassDataSource<NearHolidaysApp>(Shared = SharedType.PerClass)]
public sealed class CityHolidayTests(NearHolidaysApp app)
{
    private const string Salta = "AR-66028050";

    /// <summary>The next run of the job may be after the holiday.</summary>
    [Test]
    public async Task BranchThatIsPutInService_IsAskedAtOnce_ForTheHolidaysThatAreNear()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ready = await client.ReadyAsync(await client.NewAsync());
        var before = await ToldAsync(business, "asked");

        using var launched = await client.ActAsync(HttpMethod.Post, ready, "launch");
        launched.EnsureSuccessStatusCode();
        var asked = await ToldAsync(business, "asked");
        await AskAsync(business);

        var read = await client.JsonAsync($"branches/{ready.Id()}");
        var opening = await client.JsonAsync($"branches/{ready.Id()}/opening?at={app.OfTheCountry:yyyy-MM-dd}T12:30");
        await Assert.That(before).IsEmpty();
        await Assert
            .That((asked.Single().Text("key"), Ids(asked.Single())))
            .IsEqualTo(("near-country", $"{ready.Id()}"));
        await Assert.That(await ToldAsync(business, "asked")).Count().IsEqualTo(1);
        await Assert.That(read.Line("pendingHolidays", "key")).IsEqualTo("near-country");
        await Assert.That(opening.GetProperty("opening").GetProperty("holiday").Text("key")).IsEqualTo("near-country");
    }

    /// <summary>
    /// Whoever moves has the holidays of the other city: it is asked for these, and nobody waits for the ones of
    /// before.
    /// </summary>
    [Test]
    public async Task BranchThatMoves_IsAskedForTheOnesOfItsNewCity()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();

        await MoveAsync(client, branch, Salta);
        var there = await PendingAsync(client, branch);
        await MoveAsync(client, branch, BranchSteps.BuenosAires);

        await Assert.That(there).IsEqualTo("near-country near-salta");
        await Assert.That(await PendingAsync(client, branch)).IsEqualTo("near-country");
        await Assert
            .That((await ToldAsync(business, "asked")).Select(one => one.Text("key")))
            .IsEquivalentTo(["near-country", "near-salta"]);
    }

    /// <summary>
    /// Nobody opens a day that somebody closed: it stays as it is, and is marked until it is looked at or the branch
    /// comes back.
    /// </summary>
    [Test]
    public async Task DayThatWasClosedForAHolidayOfAnotherCity_IsMarked()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        await MoveAsync(client, branch, Salta);
        using var answered = await AnswerAsync(client, "closed", branch);
        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");

        await MoveAsync(client, branch, BranchSteps.BuenosAires);
        var elsewhere = await DateAsync();
        await AskAsync(business);
        var later = await DateAsync();
        await MoveAsync(client, branch, Salta);

        await Assert
            .That((elsewhere, later, await DateAsync()))
            .IsEqualTo(("closed True", "closed True", "closed False"));
        await Assert.That(await ToldAsync(business, "unanswered")).IsEmpty();

        async Task<string> DateAsync()
        {
            var read = await client.JsonAsync($"branches/{branch.Id()}");
            var date = read.GetProperty("schedule").GetProperty("specialDates").EnumerateArray().Single();
            return $"{date.GetProperty("hours").Text("kind")} {date.GetProperty("needsReview").GetBoolean()}";
        }
    }

    /// <summary>
    /// "As usual" for a day that is as any other there says nothing, and others hear that it counts no more.
    /// </summary>
    [Test]
    public async Task AsUsual_OfAHolidayOfAnotherCity_CountsNoMore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        await MoveAsync(client, branch, Salta);
        using var answered = await AnswerAsync(client, "asUsual", branch);
        answered.EnsureSuccessStatusCode();

        await MoveAsync(client, branch, BranchSteps.BuenosAires);

        await Assert.That((await ToldAsync(business, "unanswered")).Single().Text("key")).IsEqualTo("near-salta");
    }

    /// <summary>A branch that is converted follows its city as one that moves, on the road and back.</summary>
    [Test]
    public async Task BranchThatIsConverted_HasTheHolidaysOfItsCity()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        await MoveAsync(client, branch, Salta);
        using var answered = await AnswerAsync(client, "asUsual", branch);
        answered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM branches.holiday_answers WHERE branch_id = '{branch.Id()}' AND answer IS NULL"
        );

        await ConvertAsync(
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(app.OfTheCountry),
                confirms = true,
            }
        );
        var onTheRoad = await PendingAsync(client, branch);
        await ConvertAsync(
            new
            {
                type = "dining_room",
                address = new
                {
                    locality = BranchSteps.BuenosAires,
                    street = "Honduras",
                    number = "5500",
                    foundBy = "byHand",
                },
                hours = BranchSteps.Palermo(),
                confirms = true,
            }
        );

        await Assert.That((onTheRoad, await PendingAsync(client, branch))).IsEqualTo(("near-country", "near-country"));
        await Assert.That((await ToldAsync(business, "unanswered")).Single().Text("key")).IsEqualTo("near-salta");

        async Task ConvertAsync(object how)
        {
            var read = await client.JsonAsync($"branches/{branch.Id()}");
            var body = JsonSerializer.SerializeToNode(how, JsonSerializerOptions.Web)!;
            body["expectedScheduleVersion"] = read.GetProperty("schedule").GetProperty("version").GetInt64();
            using var converted = await client.ActAsync(HttpMethod.Post, read, "conversion", body);
            await Assert
                .That(converted.StatusCode)
                .IsEqualTo(HttpStatusCode.NoContent)
                .Because(await converted.ProblemAsync());
        }
    }

    /// <summary>
    /// The holiday went and came back while the branch was elsewhere: it still closed a day that its city does not
    /// keep.
    /// </summary>
    [Test]
    public async Task HolidayThatComesBack_LeavesTheMarkOfABranchThatIsElsewhere()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var (gone, stays) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        await MoveAsync(client, gone, Salta);
        await MoveAsync(client, stays, Salta);
        using var answered = await AnswerAsync(client, "closed", gone);
        answered.EnsureSuccessStatusCode();
        await MoveAsync(client, gone, BranchSteps.BuenosAires);

        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.holiday_questions SET is_gone = true WHERE tenant_id = '{business}' AND holiday_key = 'near-salta'"
        );
        await AskAsync(business);

        var read = await client.JsonAsync($"branches/{gone.Id()}");
        var date = read.GetProperty("schedule").GetProperty("specialDates").EnumerateArray().Single();
        await Assert.That(date.GetProperty("needsReview").GetBoolean()).IsTrue();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<bool>(
                    $"SELECT is_gone FROM branches.holiday_questions WHERE tenant_id = '{business}' AND holiday_key = 'near-salta'"
                )
            )
            .IsFalse();
    }

    private static async Task MoveAsync(HttpClient client, JsonElement branch, string locality)
    {
        using var moved = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "relocation",
            new
            {
                locality,
                street = "Caseros",
                number = "100",
                foundBy = "byHand",
            }
        );
        await Assert.That(moved.StatusCode).IsEqualTo(HttpStatusCode.NoContent).Because(await moved.ProblemAsync());
    }

    private static async Task<string> PendingAsync(HttpClient client, JsonElement branch) =>
        (await client.JsonAsync($"branches/{branch.Id()}")).Line("pendingHolidays", "key");

    private static string Ids(JsonElement told) => told.Line("branchIds");

    private Task<HttpResponseMessage> AnswerAsync(HttpClient client, string answer, JsonElement branch) =>
        client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR-66",
                key = "near-salta",
                date = app.OfSalta,
                branchIds = new[] { branch.Id() },
                answer,
            }
        );

    private async Task AskAsync(TenantId business)
    {
        var asked = await app.SystemFor(business).SendAsync<AskHolidays, Result>(new(TimeProvider.System.GetUtcNow()));
        await Assert.That(asked.Value!.IsFailure ? asked.Value.Error.Code : null).IsNull();
    }

    private async Task<JsonElement[]> ToldAsync(TenantId business, string what)
    {
        var told = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT coalesce(json_agg(payload::json ORDER BY id), '[]')::text FROM branches.outbox_messages
            WHERE tenant_id = '{business}' AND subject = 'frappe.branches.holiday.{what}.v1'
            """
        );
        return [.. JsonSerializer.Deserialize<JsonElement>(told!).EnumerateArray()];
    }
}
