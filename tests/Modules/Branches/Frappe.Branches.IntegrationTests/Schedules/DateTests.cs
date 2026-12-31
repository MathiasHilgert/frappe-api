using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>What a branch does on one date, and what is changed at the moment, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class DateTests(BranchesApp app)
{
    private static readonly string[] NoPickup = ["eatIn", "delivery"];
    private static readonly object Closed = new { hours = new { kind = "closed" }, reason = "vacation" };

    [Test]
    public async Task Date_ReplacesTheWholeDay_AndIsTakenAway()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        var day = Today(branch).AddDays(10);

        using var set = await client.PutAsync(branch, $"special-dates/{Text(day)}", Closed);
        var read = await ReadAsync(client, branch);
        var opening = await OpeningAsync(client, branch, day, "10:00");
        using var cleared = await client.ClearAsync(read, $"special-dates/{Text(day)}");
        var after = await ReadAsync(client, branch);

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(read.GetProperty("schedule").GetProperty("specialDates")[0].GetRawText())
            .IsEqualTo(
                $$"""{"date":"{{Text(day)}}","hours":{"kind":"closed","shifts":[]},"services":{"eatIn":null,"pickup":null,"delivery":null},"reason":"vacation","holiday":null,"needsReview":false}"""
            );
        await Assert.That((opening.Text("decidedBy"), opening.Text("reason"))).IsEqualTo(("date", "vacation"));
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.GetProperty("schedule").GetProperty("specialDates").GetArrayLength()).IsEqualTo(0);
        await Assert.That((await OpeningAsync(client, branch, day, "10:00")).Text("decidedBy")).IsEqualTo("week");
    }

    /// <summary>Delivery has hours of its own, so a date with hours says those too.</summary>
    [Test]
    public async Task DateWithHours_SaysTheOnesOfEveryWayOfServingThatHasItsOwn()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        var route = $"special-dates/{Text(Today(branch).AddDays(3))}";
        var hours = BranchSteps.Day("20:00-02:00");

        using var missing = await client.PutAsync(branch, route, new JsonObject { ["hours"] = hours.DeepClone() });
        using var set = await client.PutAsync(
            branch,
            route,
            new JsonObject
            {
                ["hours"] = hours,
                ["services"] = new JsonObject { ["delivery"] = new JsonObject { ["kind"] = "allDay" } },
            }
        );

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(await missing.ProblemAsync())
            .Contains("branches.schedule.services_missing")
            .And.Contains("delivery");
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>The other way round: the date was there first, and delivery gets hours of its own after it.</summary>
    [Test]
    public async Task WeekThatGivesAServiceItsOwn_IsRefused_UntilTheDatesAheadSayItToo()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client, allDay: true);
        var day = Text(Today(branch).AddDays(3));
        var date = new JsonObject { ["hours"] = BranchSteps.Day("10:00-17:00") };
        using var set = await client.PutAsync(branch, $"special-dates/{day}", date);
        set.EnsureSuccessStatusCode();

        var loaded = await ReadAsync(client, branch);
        using var refused = await client.PutAsync(loaded, "hours", BranchSteps.Palermo());
        date["services"] = new JsonObject { ["delivery"] = BranchSteps.Day("12:00-15:00") };
        using var said = await client.PutAsync(loaded, $"special-dates/{day}", date);
        using var taken = await client.PutAsync(await ReadAsync(client, branch), "hours", BranchSteps.Palermo());

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert
            .That(await refused.ProblemAsync())
            .Contains("branches.schedule.loaded_without_services")
            .And.Contains($"{day} (delivery)");
        await Assert.That(said.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(taken.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task DateThatCannotBe_IsRefused()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        var today = Today(branch);

        await AssertRefusedAsync(Text(today.AddDays(-1)), Closed, "branches.schedule.date_passed");
        await AssertRefusedAsync(Text(today.AddYears(3)), Closed, "branches.schedule.date_too_far");
        await AssertRefusedAsync("someday", Closed, "platform.request");
        await AssertRefusedAsync(
            Text(today),
            new { hours = new { kind = "closed" }, reason = "sold" },
            "branches.reason.unknown"
        );
        await AssertRefusedAsync(
            Text(today),
            new { hours = new { kind = "allDay" }, reason = "vacation" },
            "branches.reason.not_expected"
        );
        await AssertRefusedAsync(Text(today), new { hours = (object?)null }, "hours");
        await AssertRefusedAsync(
            Text(today),
            new JsonObject
            {
                ["hours"] = BranchSteps.Day("01:00-04:00"),
                ["services"] = new JsonObject { ["delivery"] = new JsonObject { ["kind"] = "closed" } },
            },
            "past_day_end"
        );

        async Task AssertRefusedAsync(string date, object body, string says)
        {
            using var refused = await client.PutAsync(branch, $"special-dates/{date}", body);
            await Assert.That((int)refused.StatusCode).IsBetween(400, 422);
            await Assert.That(await refused.ProblemAsync()).Contains(says);
        }
    }

    /// <summary>A double click pauses once, and both are told the same end.</summary>
    [Test]
    public async Task Pause_IsMadeOnce_AndEndsByItsId()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client, allDay: true);
        var key = Guid.CreateVersion7().ToString();
        object body = new
        {
            service = "delivery",
            minutes = 1,
            reason = "vacation",
        };

        using var first = await client.PostAsync(branch, "pauses", body, key);
        using var second = await client.PostAsync(branch, "pauses", body, key);
        var pause = await first.JsonAsync();
        var paused = await ReadAsync(client, branch);
        using var ended = await client.DeleteAsync(BranchSteps.At($"branches/{branch.Id()}/pauses/{pause.Id()}"));
        using var again = await client.DeleteAsync(BranchSteps.At($"branches/{branch.Id()}/pauses/{pause.Id()}"));
        using var asAnOpening = await client.DeleteAsync(
            BranchSteps.At($"branches/{branch.Id()}/extra-openings/{pause.Id()}")
        );
        var after = await ReadAsync(client, branch);

        await Assert
            .That((first.StatusCode, second.StatusCode))
            .IsEqualTo((HttpStatusCode.Created, HttpStatusCode.Created));
        await Assert.That((await second.JsonAsync()).GetRawText()).IsEqualTo(pause.GetRawText());
        await Assert
            .That(first.Headers.Location!.OriginalString)
            .EndsWith($"/branches/{branch.Id()}/pauses/{pause.Id()}");
        await Assert.That(Service(paused, "delivery").Text("decidedBy")).IsEqualTo("live");
        await Assert.That(Service(paused, "delivery").Text("reason")).IsEqualTo("vacation");
        await Assert
            .That(paused.GetProperty("opening").GetProperty("branch").GetProperty("isOpen").GetBoolean())
            .IsTrue();
        await Assert
            .That(paused.GetProperty("schedule").GetProperty("live")[0].GetRawText())
            .IsEqualTo(pause.GetRawText());
        await Assert
            .That((ended.StatusCode, again.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert.That(asAnOpening.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(after.GetProperty("schedule").GetProperty("live").GetArrayLength()).IsEqualTo(0);
        await Assert.That(Service(after, "delivery").GetProperty("isOpen").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task BranchThatIsClosedToday_IsOpenedForAWhile()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        using var closed = await client.PutAsync(branch, $"special-dates/{Text(Today(branch))}", Closed);
        closed.EnsureSuccessStatusCode();

        using var opened = await client.PostAsync(branch, "extra-openings", new { service = "all", restOfDay = true });
        var doors = (await ReadAsync(client, branch)).GetProperty("opening").GetProperty("branch");

        await Assert.That(opened.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(opened.Headers.Location!.OriginalString)
            .EndsWith($"/branches/{branch.Id()}/extra-openings/{(await opened.JsonAsync()).Id()}");
        await Assert
            .That((doors.GetProperty("isOpen").GetBoolean(), doors.Text("decidedBy")))
            .IsEqualTo((true, "live"));
        await Assert.That(doors.Text("openUntil")).EndsWith("T05:00:00-03:00");
    }

    [Test]
    [Arguments("""{"service":"all"}""", 400, "branches.live.end_invalid")]
    [Arguments("""{"service":"all","minutes":5,"restOfDay":true}""", 400, "branches.live.end_invalid")]
    [Arguments("""{"service":"all","minutes":0}""", 400, "branches.live.end_invalid")]
    [Arguments("""{"service":"all","minutes":99999999}""", 422, "branches.live.too_late")]
    [Arguments("""{"service":"all","until":"2020-01-01T00:00:00Z"}""", 422, "branches.live.end_passed")]
    [Arguments("""{"service":"all","until":"9999-12-31T23:59:59Z"}""", 422, "branches.live.too_late")]
    [Arguments("""{"service":"all","until":"2020-01-01T00:00:00"}""", 400, "branches.live.instant_invalid")]
    [Arguments("""{"service":"all","until":"2020-01-01"}""", 400, "branches.live.instant_invalid")]
    [Arguments("""{"service":"everything","minutes":5}""", 400, "platform.request")]
    [Arguments("""{"minutes":5}""", 400, "platform.request")]
    [Arguments("""{"service":"all","minutes":1,"reason":"sold"}""", 400, "branches.reason.unknown")]
    public async Task PauseThatCannotBe_IsRefused(string body, int status, string says)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);

        using var refused = await client.PostAsync(branch, "pauses", JsonSerializer.Deserialize<JsonElement>(body));

        await Assert.That((int)refused.StatusCode).IsEqualTo(status);
        await Assert.That(await refused.ProblemAsync()).Contains(says);
    }

    [Test]
    public async Task OnlyABranchThatWorks_IsPaused()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var preparing = await client.NewAsync();

        using var refused = await client.PostAsync(preparing, "pauses", new { service = "all", minutes = 5 });

        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.not_in_service");
    }

    /// <summary>
    /// One opens delivery and another pauses everything at once: the last thing that was done wins, however soon.
    /// </summary>
    [Test]
    public async Task PauseOfEverything_RightAfterAnOpening_StopsItToo()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);

        for (var round = 0; round < 5; round++)
        {
            using var opened = await client.PostAsync(
                branch,
                "extra-openings",
                new { service = "delivery", restOfDay = true }
            );
            using var paused = await client.PostAsync(branch, "pauses", new { service = "all", minutes = 5 });
            var read = await ReadAsync(client, branch);

            await Assert.That(paused.StatusCode).IsEqualTo(HttpStatusCode.Created);
            await Assert.That(Service(read, "delivery").GetProperty("isOpen").GetBoolean()).IsFalse();
        }
    }

    [Test]
    public async Task WhatIsNotOffered_IsNeitherPausedNorOpened()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);

        using var paused = await client.PostAsync(branch, "pauses", new { service = "pickup", minutes = 5 });
        using var opened = await client.PostAsync(branch, "extra-openings", new { service = "pickup", minutes = 5 });

        await Assert.That(await paused.ProblemAsync()).Contains("branches.live.not_offered");
        await Assert.That(await opened.ProblemAsync()).Contains("branches.live.not_offered");
    }

    /// <summary>What was paused does not wait for the branch to come back.</summary>
    [Test]
    public async Task ClosingForGood_EndsWhatWasPaused()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await WorkingAsync(client);
        using var paused = await client.PostAsync(branch, "pauses", new { service = "all", restOfDay = true });
        paused.EnsureSuccessStatusCode();

        using var closed = await proven.ActAsync(HttpMethod.Post, branch, "closure", new { reason = "sold" });
        using var reopened = await client.ActAsync(
            HttpMethod.Post,
            await ReadAsync(client, branch),
            "reopening",
            new { }
        );
        using var launched = await client.ActAsync(HttpMethod.Post, await ReadAsync(client, branch), "launch");

        await Assert
            .That((closed.StatusCode, reopened.StatusCode, launched.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert
            .That((await ReadAsync(client, branch)).GetProperty("schedule").GetProperty("live").GetArrayLength())
            .IsEqualTo(0);
    }

    [Test]
    public async Task TagOfABranch_ChangesWhenAPauseEndsByItself()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        using var paused = await client.PostAsync(branch, "pauses", new { service = "all", minutes = 5 });
        paused.EnsureSuccessStatusCode();
        var before = await TagAsync();

        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.live_changes SET ends_at = now() WHERE schedule_id = '{branch.Id()}'"
        );

        await Assert.That(await TagAsync()).IsNotEqualTo(before);

        async Task<string> TagAsync()
        {
            using var read = await client.GetAsync(BranchSteps.At($"branches/{branch.Id()}"));
            return read.Headers.ETag!.Tag;
        }
    }

    /// <summary>They wait for each other, and only the last one goes on.</summary>
    [Test]
    public async Task ManyPausesAtOnce_LeaveOneInForce()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);

        var answers = await Task.WhenAll(
            Enumerable
                .Range(1, 6)
                .Select(minutes => client.PostAsync(branch, "pauses", new { service = "all", minutes }))
        );
        var made = answers.Count(answer => answer.StatusCode is HttpStatusCode.Created);
        foreach (var answer in answers)
            answer.Dispose();

        await Assert.That(made).IsEqualTo(6);
        await Assert
            .That((await ReadAsync(client, branch)).GetProperty("schedule").GetProperty("live").GetArrayLength())
            .IsEqualTo(1);
    }

    [Test]
    [Arguments("branches.schedule.edit", 204, 403)]
    [Arguments("branches.schedule.pause", 403, 201)]
    [Arguments("branches.branch.edit", 403, 403)]
    public async Task EachAct_AsksForItsPermission(string permission, int date, int pause)
    {
        var business = await app.NewTenantAsync();
        using var owner = app.Owner(business);
        var branch = await WorkingAsync(owner);
        using var client = app.HttpFor(business, permission);

        using var dating = await client.PutAsync(branch, $"special-dates/{Text(Today(branch).AddDays(1))}", Closed);
        using var pausing = await client.PostAsync(branch, "pauses", new { service = "all", minutes = 5 });

        await Assert.That(((int)dating.StatusCode, (int)pausing.StatusCode)).IsEqualTo((date, pause));
    }

    [Test]
    public async Task ScheduleOfAnotherBusiness_IsNotFound()
    {
        using var owner = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(owner);
        using var pause = await owner.PostAsync(branch, "pauses", new { service = "all", minutes = 5 });
        var id = (await pause.JsonAsync()).Id();
        using var other = app.Owner(await app.NewTenantAsync());

        using var date = await other.PutAsync(branch, $"special-dates/{Text(Today(branch))}", Closed);
        using var clear = await other.ClearAsync(branch, $"special-dates/{Text(Today(branch))}");
        using var pausing = await other.PostAsync(branch, "pauses", new { service = "all", minutes = 5 });
        using var ending = await other.DeleteAsync(BranchSteps.At($"branches/{branch.Id()}/pauses/{id}"));

        foreach (var answer in new[] { date, clear, pausing, ending })
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly Today(JsonElement branch) =>
        DateOnly.ParseExact(
            branch.GetProperty("opening").Text("businessDay"),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture
        );

    private static JsonElement Service(JsonElement branch, string service) =>
        branch.GetProperty("opening").GetProperty("services").GetProperty(service);

    private static Task<JsonElement> ReadAsync(HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");

    private static async Task<JsonElement> OpeningAsync(
        HttpClient client,
        JsonElement branch,
        DateOnly day,
        string hour
    ) =>
        (await client.JsonAsync($"branches/{branch.Id()}/opening?at={Text(day)}T{hour}"))
            .GetProperty("opening")
            .GetProperty("branch");

    private static async Task<JsonElement> WorkingAsync(HttpClient client, bool allDay = false)
    {
        var ready = await client.ReadyAsync(await client.NewAsync());
        using var offers = await client.EditAsync(ready, new { offers = NoPickup });
        offers.EnsureSuccessStatusCode();
        if (allDay)
        {
            var hours = BranchSteps.Palermo();
            hours["services"] = null;
            foreach (var day in BranchSteps.Days)
                hours["week"]![day] = new JsonObject { ["kind"] = "allDay" };

            using var set = await client.PutAsync(ready, "hours", hours);
            set.EnsureSuccessStatusCode();
        }

        using var launched = await client.ActAsync(HttpMethod.Post, await ReadAsync(client, ready), "launch");
        launched.EnsureSuccessStatusCode();
        return await ReadAsync(client, ready);
    }
}
