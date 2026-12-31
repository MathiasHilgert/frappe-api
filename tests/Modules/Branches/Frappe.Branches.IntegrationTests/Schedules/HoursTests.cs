using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>When a branch is open, loaded and asked over HTTP. 29 June 2027 is a Tuesday.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class HoursTests(BranchesApp app)
{
    private const string Tuesday = "2027-06-29";
    private const string Wednesday = "2027-06-30";

    private static readonly string[] Everything = ["eatIn", "pickup", "delivery"];
    private static readonly string[] NoPickup = ["eatIn", "delivery"];
    private static readonly string[] NoDelivery = ["eatIn", "pickup"];

    [Test]
    public async Task Hours_AreReadAsTheyWereSent()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var sent = BranchSteps.Palermo();
        sent["week"]!["sunday"] = new JsonObject { ["kind"] = "allDay" };
        sent["week"]!["monday"] = new JsonObject { ["kind"] = "closed" };

        using var set = await client.PutAsync(branch, "hours", sent);
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var hours = read.GetProperty("schedule").GetProperty("hours");

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(read.Line("missing")).DoesNotContain("hours");
        await Assert
            .That(hours.GetProperty("week").GetProperty("tuesday").GetRawText())
            .IsEqualTo("""{"kind":"shifts","shifts":[{"from":"09:00","to":"13:00"},{"from":"19:00","to":"01:00"}]}""");
        await Assert
            .That(hours.GetProperty("week").GetProperty("sunday").GetRawText())
            .IsEqualTo("""{"kind":"allDay","shifts":[]}""");
        await Assert
            .That(hours.GetProperty("week").GetProperty("monday").GetRawText())
            .IsEqualTo("""{"kind":"closed","shifts":[]}""");
        await Assert.That(hours.GetProperty("lastOrderMinutes").GetInt32()).IsEqualTo(30);
        await Assert.That(hours.GetProperty("services").GetProperty("pickup").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(hours.GetProperty("services").GetProperty("delivery").GetProperty("lastOrderMinutes").GetInt32())
            .IsEqualTo(15);
    }

    /// <summary>What was read is what is sent: whoever copies it changes nothing.</summary>
    [Test]
    public async Task HoursThatWereRead_AreSentBackAsTheyAre()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        using var again = await client.PutAsync(read, "hours", read.GetProperty("schedule").GetProperty("hours"));
        var after = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(after.GetProperty("schedule").GetRawText())
            .IsEqualTo(read.GetProperty("schedule").GetRawText());
    }

    /// <summary>The cases of the design, on a branch that works.</summary>
    [Test]
    [Arguments($"{Tuesday}T14:00", false, null, "19:00", "week")]
    [Arguments($"{Wednesday}T00:40", true, "01:00", null, "week")]
    [Arguments($"{Wednesday}T01:30", false, null, "09:00", "week")]
    [Arguments($"{Tuesday}T09:00", true, "13:00", null, "week")]
    public async Task Opening_IsToldForAnyMoment(string at, bool isOpen, string? until, string? opens, string decidedBy)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);

        var opening = (await client.JsonAsync($"branches/{branch.Id()}/opening?at={at}")).GetProperty("opening");
        var doors = opening.GetProperty("branch");

        await Assert.That(opening.Text("businessDay")).IsEqualTo(Tuesday);
        await Assert.That(doors.GetProperty("isOpen").GetBoolean()).IsEqualTo(isOpen);
        await Assert.That(Clock(doors, "openUntil")).IsEqualTo(until);
        await Assert.That(Clock(doors, "opensAt")).IsEqualTo(opens);
        await Assert.That(doors.Text("decidedBy")).IsEqualTo(decidedBy);
    }

    [Test]
    public async Task EachWayOfServing_SaysItsOwn_WithTheOffsetOfTheBranch()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        using var offers = await client.EditAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            new { offers = NoPickup }
        );
        offers.EnsureSuccessStatusCode();

        var asked = await client.JsonAsync($"branches/{branch.Id()}/opening?at={Wednesday}T01:30");
        var services = asked.GetProperty("opening").GetProperty("services");

        await Assert.That(asked.Text("asOf")).IsEqualTo($"{Wednesday}T01:30:00-03:00");
        await Assert.That(services.GetProperty("eatIn").GetProperty("isOpen").GetBoolean()).IsFalse();
        await Assert.That(services.GetProperty("pickup").Text("decidedBy")).IsEqualTo("notOffered");
        await Assert.That(services.GetProperty("delivery").GetProperty("isOpen").GetBoolean()).IsTrue();
        await Assert.That(services.GetProperty("delivery").GetProperty("acceptsOrders").GetBoolean()).IsTrue();
        await Assert
            .That(services.GetProperty("delivery").Text("ordersUntil"))
            .IsEqualTo($"{Wednesday}T01:45:00-03:00");
    }

    [Test]
    public async Task BranchInPreparation_AndOneOfABusinessThatDoesNotWork_AreClosed_AndSayWhy()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        set.EnsureSuccessStatusCode();

        await Assert.That(await DecidedByAsync()).IsEqualTo("life");
        await app.LaunchAsync(branch.Id());
        await Assert.That(await DecidedByAsync()).IsEqualTo("week");
        app.Businesses.Say(business, app.Businesses.Of(business) with { IsActive = false });
        await Assert.That(await DecidedByAsync()).IsEqualTo("business");

        async Task<string> DecidedByAsync() =>
            (await client.JsonAsync($"branches/{branch.Id()}/opening?at={Tuesday}T10:00"))
                .GetProperty("opening")
                .GetProperty("branch")
                .Text("decidedBy");
    }

    [Test]
    public async Task ListAndRead_SayWhetherItIsOpenNow_TheSameWay()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var always = BranchSteps.Palermo();
        foreach (var day in BranchSteps.Days)
            always["week"]![day] = new JsonObject { ["kind"] = "allDay" };

        using var set = await client.PutAsync(branch, "hours", always);
        set.EnsureSuccessStatusCode();
        await app.LaunchAsync(branch.Id());

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var listed = (await client.JsonAsync("branches")).GetProperty("items")[0];

        await Assert
            .That(read.GetProperty("opening").GetProperty("branch").GetProperty("isOpen").GetBoolean())
            .IsTrue();
        await Assert
            .That(listed.GetProperty("opening").GetRawText())
            .IsEqualTo(read.GetProperty("opening").GetProperty("branch").GetRawText());
    }

    [Test]
    [Arguments("yesterday")]
    [Arguments("2027-06-29")]
    [Arguments("2027-06-29T18:00:00Z")]
    [Arguments("2027-13-29T18:00")]
    [Arguments("2027-06-29T24:00")]
    [Arguments("0001-01-01T00:00")]
    [Arguments("9999-12-31T23:59")]
    [Arguments("2031-01-01T00:00")]
    public async Task MomentThatIsNotOne_OrIsTooFar_IsRefused(string at)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var refused = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}/opening?at={at}"));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains("\"field\":\"at\"").And.Contains("branches.opening.");
    }

    [Test]
    public async Task EveryMistakeOfAWeek_IsToldAtOnce_WhereItIs()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var wrong = BranchSteps.Palermo();
        wrong["lastOrderMinutes"] = 999;
        wrong["week"]!["monday"] = BranchSteps.Day("9-13");
        wrong["week"]!["tuesday"] = BranchSteps.Day("09:00-13:00", "12:00-15:00");
        wrong["week"]!["wednesday"] = BranchSteps.Day();
        wrong["week"]!["thursday"] = new JsonObject
        {
            ["kind"] = "closed",
            ["shifts"] = BranchSteps.Shifts("09:00-13:00"),
        };
        wrong["week"]!.AsObject().Remove("friday");
        wrong["services"]!["delivery"]!["week"]!["sunday"] = BranchSteps.Day("10:00-10:00");

        using var refused = await client.PutAsync(branch, "hours", wrong);
        var problem = await refused.ProblemAsync();

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        foreach (
            var field in new[]
            {
                "lastOrderMinutes",
                "week.monday.shifts[0]",
                "week.tuesday.shifts",
                "week.wednesday.shifts",
                "week.thursday.shifts",
                "week.friday",
                "services.delivery.week.sunday.shifts[0]",
            }
        )
            await Assert.That(problem).Contains($"\"field\":\"{field}\"");
    }

    /// <summary>"Saturday from 00:00 to 03:00" is the night of Friday, and it says how to write it.</summary>
    [Test]
    public async Task ShiftOfTheSmallHours_IsRefused_WithTheWayToSayIt()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var wrong = BranchSteps.Palermo();
        wrong["week"]!["saturday"] = BranchSteps.Day("00:00-03:00");

        using var refused = await client.PutAsync(branch, "hours", wrong);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("branches.schedule.past_day_end")
            .And.Contains("20:00-03:00");
    }

    [Test]
    public async Task EndOfTheDay_CountsFromTheNextOne_AndIsRefusedWhenItCutsAShift()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var hours = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        hours.EnsureSuccessStatusCode();

        using var crossing = await client.PutAsync(await ReadAsync(), "day-end", new { endsAt = "00:30" });
        using var late = await client.PutAsync(await ReadAsync(), "day-end", new { endsAt = "13:00" });
        using var none = await client.PutAsync(await ReadAsync(), "day-end", new { endsAt = "7" });
        using var set = await client.PutAsync(await ReadAsync(), "day-end", new { endsAt = "07:00" });
        var schedule = (await ReadAsync()).GetProperty("schedule");

        await Assert.That(crossing.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert
            .That(await crossing.ProblemAsync())
            .Contains("branches.schedule.day_end_crosses")
            .And.Contains("Monday 19:00-01:00")
            .And.Contains("(delivery)");
        await Assert.That(await late.ProblemAsync()).Contains("branches.schedule.day_end_too_late");
        await Assert.That(await none.ProblemAsync()).Contains("branches.schedule.hour_invalid");
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(schedule.Text("dayEndsAt")).IsEqualTo("05:00");
        await Assert.That(schedule.GetProperty("nextDayRule").Text("dayEndsAt")).IsEqualTo("07:00");

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");
    }

    /// <summary>Juana loads the hours while Martin writes the description: neither stops the other.</summary>
    [Test]
    public async Task HoursAndData_HaveVersionsApart()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        using var edited = await client.EditAsync(branch, new { name = "Palermo Viejo" });
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        using var stale = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        using var again = await client.EditAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            new { name = "Otra" }
        );

        await Assert
            .That((edited.StatusCode, set.StatusCode, stale.StatusCode, again.StatusCode))
            .IsEqualTo(
                (
                    HttpStatusCode.NoContent,
                    HttpStatusCode.NoContent,
                    HttpStatusCode.PreconditionFailed,
                    HttpStatusCode.NoContent
                )
            );
    }

    [Test]
    public async Task BranchInService_IsNotLeftWithNoHours_AndOneClosedForGoodIsNotTouched()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        var closed = new JsonObject { ["week"] = new JsonObject() };
        foreach (var day in BranchSteps.Days)
            closed["week"]![day] = new JsonObject { ["kind"] = "closed" };

        using var emptied = await client.PutAsync(await ReadAsync(), "hours", closed);
        await app.CloseForGoodAsync(branch.Id());
        using var late = await client.PutAsync(await ReadAsync(), "hours", BranchSteps.Palermo());
        using var edited = await client.EditAsync(await ReadAsync(), new { name = "Otra" });

        await Assert.That(await emptied.ProblemAsync()).Contains("branches.branch.required_in_service");
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await late.ProblemAsync()).Contains("branches.branch.closed_for_good");
        await Assert.That(await edited.ProblemAsync()).Contains("branches.branch.closed_for_good");
        await Assert
            .That((await ReadAsync()).Line("permissions"))
            .IsEqualTo("branches.branch.close branches.branch.view");

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");
    }

    /// <summary>Whoever asks who changed the hours of a Saturday also learns which ones there were.</summary>
    [Test]
    public async Task AuditOfTheHours_SaysWhatTheyWere_AndWhatTheyAre()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        var later = BranchSteps.Palermo();
        later["week"]!["saturday"] = BranchSteps.Day("10:00-16:00");
        using var changed = await client.PutAsync(await client.JsonAsync($"branches/{branch.Id()}"), "hours", later);
        changed.EnsureSuccessStatusCode();

        var kept = await app.ScalarAsOwnerAsync<string>(
            $"SELECT fields::text FROM platform.audit_targets WHERE id = '{branch.Id()}' AND fields::text LIKE '%10:00-16:00%'"
        );

        await Assert.That(kept).Contains("09:00-13:00").And.Contains("\"before\"").And.Contains("\"after\"");
    }

    [Test]
    public async Task FoodTruck_HasNoHours_AndLacksStops()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync(type: "food_truck");

        using var refused = await client.PutAsync(branch, "hours", BranchSteps.Palermo());

        await Assert.That(await refused.ProblemAsync()).Contains("branches.schedule.only_stops");
        await Assert.That(branch.Line("missing")).Contains("stops");
    }

    [Test]
    [Arguments("", 403, 403)]
    [Arguments("branches.branch.view", 200, 403)]
    [Arguments("branches.branch.edit", 403, 403)]
    [Arguments("branches.schedule.edit", 403, 204)]
    public async Task Hours_AskForTheirPermission(string permission, int asked, int changed)
    {
        var business = await app.NewTenantAsync();
        using var owner = app.Owner(business);
        var branch = await owner.NewAsync();
        using var client = app.HttpFor(business, permission.Length == 0 ? [] : [permission]);

        using var opening = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}/opening"));
        using var hours = await client.PutAsync(branch, "hours", BranchSteps.Palermo());

        await Assert.That(((int)opening.StatusCode, (int)hours.StatusCode)).IsEqualTo((asked, changed));
    }

    [Test]
    public async Task HoursOfAnotherBusiness_AreNotFound()
    {
        using var owner = app.Owner(await app.NewTenantAsync());
        var branch = await owner.NewAsync();
        using var other = app.Owner(await app.NewTenantAsync());

        using var opening = await other.GetAsync(BranchSteps.At($"branches/{branch.Id()}/opening"));
        using var hours = await other.PutAsync(branch, "hours", BranchSteps.Palermo());
        using var end = await other.PutAsync(branch, "day-end", new { endsAt = "06:00" });

        foreach (var answer in new[] { opening, hours, end })
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    /// <summary>Two who saw the same hours do not both change them.</summary>
    [Test]
    public async Task ManyWhoChangeTheSameHoursAtOnce_AreNotAllHeard()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();

        var answers = await Task.WhenAll(
            Enumerable
                .Range(1, 8)
                .Select(minutes =>
                {
                    var hours = BranchSteps.Palermo();
                    hours["lastOrderMinutes"] = minutes;
                    return client.PutAsync(branch, "hours", hours);
                })
        );
        var codes = answers.Select(answer => answer.StatusCode).ToList();
        foreach (var answer in answers)
            answer.Dispose();

        await Assert.That(codes.Count(code => code is HttpStatusCode.NoContent)).IsEqualTo(1);
        await Assert.That(codes.Count(code => code is HttpStatusCode.PreconditionFailed)).IsEqualTo(7);
    }

    [Test]
    [Arguments("7")]
    [Arguments("\"7\"")]
    [Arguments("\"allDay, shifts\"")]
    [Arguments("\"closed, allDay\"")]
    [Arguments("null")]
    public async Task DayThatIsNoneOfThoseThereAre_IsRefused(string kind)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var hours = BranchSteps.Palermo();
        hours["week"]!["monday"] = new JsonObject { ["kind"] = JsonNode.Parse(kind) };

        using var refused = await client.PutAsync(branch, "hours", hours);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>It is open only for delivery, so it does not work without it.</summary>
    [Test]
    public async Task BranchInService_KeepsOfferingSomethingThatOpens()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var hours = BranchSteps.Palermo();
        foreach (var day in BranchSteps.Days)
            hours["week"]![day] = new JsonObject { ["kind"] = "closed" };

        using var set = await client.PutAsync(branch, "hours", hours);
        set.EnsureSuccessStatusCode();
        await Assert.That((await ReadAsync()).Line("missing")).Contains("hours");
        using var offered = await client.EditAsync(await ReadAsync(), new { offers = Everything });
        offered.EnsureSuccessStatusCode();
        await Assert.That((await ReadAsync()).Line("missing")).DoesNotContain("hours");
        await app.LaunchAsync(branch.Id());

        using var refused = await client.EditAsync(await ReadAsync(), new { offers = NoDelivery });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.required_in_service");

        async Task<JsonElement> ReadAsync() => await client.JsonAsync($"branches/{branch.Id()}");
    }

    private static string? Clock(JsonElement openness, string field) =>
        openness.GetProperty(field).GetString()?.Substring(11, 5);

    private async Task<JsonElement> WorkingAsync(HttpClient client)
    {
        var branch = await client.NewAsync();
        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        set.EnsureSuccessStatusCode();
        await app.LaunchAsync(branch.Id());
        return branch;
    }
}
