using System.Net;
using System.Text.Json;
using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Branches.IntegrationTests.Stops;
using Frappe.Branches.IntegrationTests.Support;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// What a business is asked of each holiday, and what it answers. The one of the first of May is of the whole country,
/// and falls next year.
/// </summary>
[ClassDataSource<EndOfYearApp>(Shared = SharedType.PerClass)]
public sealed class HolidayTests(EndOfYearApp app)
{
    private const string Salta = "AR-66028050";

    private static readonly int Year = TimeProvider.System.GetUtcNow().Year + 1;
    private static readonly DateOnly LabourDay = new(Year, 5, 1);
    private static readonly object Closed = new { delivery = new { kind = "closed" } };

    /// <summary>
    /// One request for the business that names its branches, and one reminder with the ones that are left.
    /// </summary>
    [Test]
    public async Task Business_IsAskedFifteenDaysBefore_AndRemindedThreeDaysBefore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (one, other) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        await client.NewAsync("En preparación");

        await AskAsync(business, LabourDay.AddDays(-16));
        var early = await ToldAsync(business, "asked");
        await AskAsync(business, LabourDay.AddDays(-15));
        await AskAsync(business, LabourDay.AddDays(-14));
        var asked = await ToldAsync(business, "asked");
        using var answered = await AnswerAsync(client, "closed", one);
        await AskAsync(business, LabourDay.AddDays(-3));
        await AskAsync(business, LabourDay.AddDays(-2));
        var reminded = (await ToldAsync(business, "asked"))[1..];

        await Assert.That(early).IsEmpty();
        await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var first = asked.Single();
        await Assert
            .That(
                (
                    first.Text("calendar"),
                    first.Text("key"),
                    first.Text("date"),
                    first.GetProperty("isReminder").GetBoolean()
                )
            )
            .IsEqualTo(("AR", "labour-day", $"{LabourDay:yyyy-MM-dd}", false));
        await Assert.That(Ids(first)).IsEquivalentTo([one.Id(), other.Id()]);
        await Assert.That(reminded.Single().GetProperty("isReminder").GetBoolean()).IsTrue();
        await Assert.That(Ids(reminded.Single())).IsEquivalentTo([other.Id()]);
    }

    /// <summary>
    /// Those of one religion are for its people, and those of the public offices for these: nobody is asked for them.
    /// </summary>
    [Test]
    public async Task OnlyDaysOff_AndCommercialDates_AreAsked()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.WorkingAsync();

        for (var month = 1; month <= 12; month++)
        {
            await AskAsync(business, new(Year, month, 1));
            await AskAsync(business, new(Year, month, 15));
        }

        var keys = (await ToldAsync(business, "asked"))
            .Select(one => one.Text("key"))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        await Assert.That(keys).Contains("christmas").And.Contains("mothers-day").And.Contains("guemes");
        await Assert.That(keys).DoesNotContain("yom-kippur").And.DoesNotContain("holy-thursday");
        await Assert.That(keys).DoesNotContain("battle-of-salta");
    }

    /// <summary>A holiday of a province is asked to the branches that are there.</summary>
    [Test]
    public async Task HolidayOfAPlace_IsAskedToItsBranches()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        await client.WorkingAsync("Buenos Aires");
        var salta = await client.WorkingAsync("Salta");
        using var moved = await client.ActAsync(
            HttpMethod.Post,
            salta,
            "relocation",
            new
            {
                locality = Salta,
                street = "Caseros",
                number = "100",
                foundBy = "byHand",
            }
        );
        moved.EnsureSuccessStatusCode();

        await AskAsync(business, new(Year, 2, 10));

        var battle = (await ToldAsync(business, "asked")).Single(one => one.Text("key") is "battle-of-salta");
        await Assert.That(battle.Text("calendar")).IsEqualTo("AR-66");
        await Assert.That(Ids(battle)).IsEquivalentTo([salta.Id()]);
    }

    /// <summary>
    /// Until it is answered its normal hours count, and whoever reads is told that nobody confirmed them.
    /// </summary>
    [Test]
    public async Task HolidayThatWaits_IsShownInTheBranch_AndInItsOpening()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-10));

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var opening = await OpeningAsync(client, branch);
        var (_, seen) = await app.RunOperatorAsync(business, "show-branch", "--branch", $"{branch.Id()}");
        using var answered = await AnswerAsync(client, "asUsual", branch);
        var after = await client.JsonAsync($"branches/{branch.Id()}");
        var confirmed = await OpeningAsync(client, branch);
        await Assert
            .That(JsonSerializer.Deserialize<JsonElement>(seen.Single()).Line("pendingHolidays", "key"))
            .Contains("labour-day");

        var pending = read.GetProperty("pendingHolidays")
            .EnumerateArray()
            .Single(one => one.Text("key") is "labour-day");
        await Assert
            .That((pending.Text("calendar"), pending.Text("date")))
            .IsEqualTo(("AR", $"{LabourDay:yyyy-MM-dd}"));
        await Assert.That(pending.Text("name")).Contains("Trabajador");
        await Assert.That(opening.GetProperty("holiday").Text("key")).IsEqualTo("labour-day");
        await Assert.That(opening.GetProperty("branch").GetProperty("isOpen").GetBoolean()).IsTrue();
        await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(after.GetProperty("pendingHolidays").EnumerateArray().Any(one => one.Text("key") is "labour-day"))
            .IsFalse();
        await Assert.That(confirmed.GetProperty("holiday").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(confirmed.GetProperty("branch").Text("decidedBy")).IsEqualTo("week");
    }

    /// <summary>Loading the day by hand is an answer too: nobody is left waiting.</summary>
    [Test]
    public async Task DayThatIsLoadedByHand_WaitsNoMore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-10));
        using var loaded = await client.PutAsync(
            branch,
            $"special-dates/{LabourDay:yyyy-MM-dd}",
            new { hours = new { kind = "closed" } }
        );
        loaded.EnsureSuccessStatusCode();

        await AskAsync(business, LabourDay.AddDays(-3));

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        await Assert.That(await ToldAsync(business, "asked")).Count().IsEqualTo(1);
        await Assert.That(read.GetProperty("pendingHolidays").GetArrayLength()).IsEqualTo(0);
    }

    /// <summary>
    /// The last thing somebody did counts: an answer whose day was changed by hand is no answer any more.
    /// </summary>
    [Test]
    public async Task AnswerWhoseDayIsTakenAway_NoLongerCounts_AndItIsAskedAgain()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-15));
        using var answered = await AnswerAsync(client, "closed", branch);
        answered.EnsureSuccessStatusCode();
        var said = await ListedAsync();
        using var deleted = await client.ClearAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            $"special-dates/{LabourDay:yyyy-MM-dd}"
        );
        deleted.EnsureSuccessStatusCode();
        var after = await ListedAsync();

        await AskAsync(business, LabourDay.AddDays(-10));
        using var again = await AnswerAsync(client, "closed", branch);
        again.EnsureSuccessStatusCode();

        var twice = await ListedAsync();
        using var deletedAgain = await client.ClearAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            $"special-dates/{LabourDay:yyyy-MM-dd}"
        );
        deletedAgain.EnsureSuccessStatusCode();
        using var atOnce = await AnswerAsync(client, "closed", branch);
        atOnce.EnsureSuccessStatusCode();

        await Assert.That((said, after, twice, await ListedAsync())).IsEqualTo(("closed", null, "closed", "closed"));
        await Assert.That(await ToldAsync(business, "asked")).Count().IsEqualTo(2);

        // The same answer is news each time: its day was changed in between, with the job or without it.
        await Assert.That(await ToldAsync(business, "answered")).Count().IsEqualTo(3);

        async Task<string?> ListedAsync()
        {
            var listed = await client.JsonAsync($"branch-holidays?until={LabourDay.AddDays(5):yyyy-MM-dd}");
            return Said(
                listed.GetProperty("holidays").EnumerateArray().Single(one => one.Text("key") is "labour-day"),
                branch
            ).Now;
        }
    }

    /// <summary>
    /// "As usual" loads nothing, so there is no trace of it in the day: loading that day and deleting it does not bring
    /// it back.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AsUsual_DoesNotComeBack_WhenTheDayIsLoadedAndDeleted(bool isInAGroup)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (branch, other) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        await AskAsync(business, LabourDay.AddDays(-15));
        using var answered = await AnswerAsync(client, "asUsual", branch, other);
        answered.EnsureSuccessStatusCode();
        using var loaded = await CloseByHandAsync(client, branch, isInAGroup);
        loaded.EnsureSuccessStatusCode();
        using var deleted = await client.ClearAsync(
            await client.JsonAsync($"branches/{branch.Id()}"),
            $"special-dates/{LabourDay:yyyy-MM-dd}"
        );
        deleted.EnsureSuccessStatusCode();

        var listed = await client.JsonAsync($"branch-holidays?until={LabourDay.AddDays(5):yyyy-MM-dd}");
        await AskAsync(business, LabourDay.AddDays(-10));

        var labourDay = listed.GetProperty("holidays").EnumerateArray().Single(one => one.Text("key") is "labour-day");
        await Assert.That((Said(labourDay, branch).Now, Said(labourDay, other).Now)).IsEqualTo((null, "asUsual"));
        await Assert.That(Ids((await ToldAsync(business, "asked"))[^1])).IsEquivalentTo([branch.Id()]);
    }

    /// <summary>
    /// Others heard what it does, so they hear at once that it is not so any more, whoever changed the day.
    /// </summary>
    [Test]
    [Arguments("asUsual", "loaded")]
    [Arguments("closed", "loaded")]
    [Arguments("closed", "deleted")]
    public async Task AnswerWhoseDayIsChangedByHand_IsToldToCountNoMore(string answer, string change)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (branch, other) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        using var answered = await AnswerAsync(client, answer, branch, other);
        answered.EnsureSuccessStatusCode();
        var before = await ToldAsync(business, "unanswered");
        var (read, route) = (
            await client.JsonAsync($"branches/{branch.Id()}"),
            $"special-dates/{LabourDay:yyyy-MM-dd}"
        );

        using var changed = change is "deleted"
            ? await client.ClearAsync(read, route)
            : await client.PutAsync(read, route, new { hours = BranchSteps.Day("10:00-11:00"), services = Closed });
        changed.EnsureSuccessStatusCode();

        var told = (await ToldAsync(business, "unanswered")).Single();
        await Assert.That(before).IsEmpty();
        await Assert
            .That((told.Text("calendar"), told.Text("key"), told.Text("date"), told.GetProperty("branchId").GetGuid()))
            .IsEqualTo(("AR", "labour-day", $"{LabourDay:yyyy-MM-dd}", branch.Id()));
    }

    /// <summary>
    /// Whoever is put in service tells all that is so by then: what it answered while nobody heard of it, also of a
    /// holiday that moved since, and not what stopped being so. It is the same for one that was closed for good and
    /// opened again.
    /// </summary>
    [Test]
    public async Task Launch_TellsTheAnswersThatStand()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.ReadyAsync(await client.NewAsync("Uno"));
        var christmas = new DateOnly(Year - 1, 12, 25) > branch.Today() ? Year - 1 : Year;
        await SayAsync("labour-day", LabourDay, "asUsual");
        await SayAsync("christmas", new(christmas, 12, 25), "closed");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.holiday_questions SET is_gone = true WHERE tenant_id = '{business}' AND holiday_key = 'christmas'"
        );
        var before = await ToldAsync(business, "answered");

        await DoAsync("launch");
        var first = await KeysAsync();
        await DoAsync("closure", new { reason = "sold" });
        await DoAsync("reopening", new { });
        using var loaded = await CloseByHandAsync(client, branch, isInAGroup: false);
        loaded.EnsureSuccessStatusCode();
        await DoAsync("launch");

        await Assert.That(before).IsEmpty();
        await Assert.That(first).IsEquivalentTo(["labour-day as_usual", "christmas closed"]);
        await Assert
            .That(await KeysAsync())
            .IsEquivalentTo(["christmas closed", "christmas closed", "labour-day as_usual"]);
        await Assert.That(await ToldAsync(business, "unanswered")).IsEmpty();

        async Task<string[]> KeysAsync() =>
            [.. (await ToldAsync(business, "answered")).Select(one => $"{one.Text("key")} {one.Text("answer")}")];

        async Task DoAsync(string act, object? body = null)
        {
            var read = await client.JsonAsync($"branches/{branch.Id()}");
            using var done = await client.ActAsync(HttpMethod.Post, read, act, body);
            done.EnsureSuccessStatusCode();
        }

        async Task SayAsync(string key, DateOnly date, string answer)
        {
            using var said = await client.LoadAsync(
                "branch-holiday-answers",
                new
                {
                    calendar = "AR",
                    key,
                    date,
                    branchIds = new[] { branch.Id() },
                    answer,
                }
            );
            await Assert.That((await said.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");
        }
    }

    /// <summary>Whatever took its date away without a word, a launch never tells an answer that is not so.</summary>
    [Test]
    public async Task Launch_ForgetsAnAnswerWhoseDayIsGone()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.ReadyAsync(await client.NewAsync());
        using var answered = await AnswerAsync(client, "closed", branch);
        answered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync($"DELETE FROM branches.special_dates WHERE schedule_id = '{branch.Id()}'");

        using var launched = await client.ActAsync(
            HttpMethod.Post,
            await client.JsonAsync($"branches/{branch.Id()}"),
            "launch"
        );
        launched.EnsureSuccessStatusCode();

        await Assert.That(await ToldAsync(business, "answered")).IsEmpty();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.holiday_answers WHERE branch_id = '{branch.Id()}'"
                )
            )
            .IsEqualTo(0);
    }

    /// <summary>
    /// A food truck keeps no date with hours, so what such a date answered counts no more, and others hear it at once.
    /// </summary>
    [Test]
    public async Task ConversionThatTakesADateAway_TellsThatItsAnswerCountsNoMore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        using var answered = await AnswerAsync(client, "otherHours", [branch], BranchSteps.Day("10:00-11:00"), Closed);
        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        using var converted = await client.ActAsync(
            HttpMethod.Post,
            read,
            "conversion",
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(read.Today().AddDays(3)),
                confirms = true,
                expectedScheduleVersion = read.GetProperty("schedule").GetProperty("version").GetInt64(),
            }
        );

        await Assert
            .That(converted.StatusCode)
            .IsEqualTo(HttpStatusCode.NoContent)
            .Because(await converted.ProblemAsync());
        await Assert.That((await ToldAsync(business, "unanswered")).Single().Text("key")).IsEqualTo("labour-day");
    }

    /// <summary>The same day loaded again, or another answer to it, is news of its own.</summary>
    [Test]
    public async Task AnswerThatIsGivenAgain_IsNotToldToCountNoMore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();

        foreach (var answer in new[] { "asUsual", "closed", "closed", "asUsual" })
        {
            using var answered = await AnswerAsync(client, answer, branch);
            answered.EnsureSuccessStatusCode();
        }

        await Assert.That(await ToldAsync(business, "unanswered")).IsEmpty();
        await Assert.That((await ToldAsync(business, "answered")).Length).IsEqualTo(3);
    }

    /// <summary>A group loads what each branch takes, and the one that refuses the hours keeps what it said.</summary>
    [Test]
    public async Task AsUsual_Stays_WhenTheHoursOfThatDayAreRefused()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-15));
        using var answered = await AnswerAsync(client, "asUsual", branch);
        answered.EnsureSuccessStatusCode();

        using var loaded = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds = new[] { branch.Id() },
                date = LabourDay,
                hours = BranchSteps.Day("10:00-11:00"),
                services = new { pickup = new { kind = "closed" } },
            }
        );

        await Assert.That(await loaded.Content.ReadAsStringAsync()).Contains("branches.schedule.services_missing");
        var listed = await client.JsonAsync($"branch-holidays?until={LabourDay.AddDays(5):yyyy-MM-dd}");
        var labourDay = listed.GetProperty("holidays").EnumerateArray().Single(one => one.Text("key") is "labour-day");
        await Assert.That(Said(labourDay, branch).Now).IsEqualTo("asUsual");
    }

    [Test]
    public async Task Answer_LoadsTheDay_AndOthersHearIt()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (one, other) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        using var stranger = app.Owner(await app.NewTenantAsync());
        var foreign = await stranger.WorkingAsync();

        using var closed = await AnswerAsync(client, "closed", one, foreign);
        var results = await closed.JsonAsync();
        using var hours = await AnswerAsync(
            client,
            "otherHours",
            [other],
            BranchSteps.Day("12:00-17:00"),
            new { delivery = new { kind = "closed" } }
        );
        var ofOne = await OpeningAsync(client, one);
        var ofOther = await OpeningAsync(client, other);
        using var usual = await AnswerAsync(client, "asUsual", one);
        var back = await OpeningAsync(client, one);

        await Assert.That(results.Line("results", "outcome")).IsEqualTo("loaded notFound");
        await Assert.That(hours.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ofOne.GetProperty("branch").GetProperty("isOpen").GetBoolean()).IsFalse();
        await Assert.That(ofOther.GetProperty("branch").Text("openUntil")).Contains("T17:00:00");
        await Assert.That(back.GetProperty("branch").Text("decidedBy")).IsEqualTo("week");
        await Assert
            .That((await ToldAsync(business, "answered")).Select(told => told.Text("answer")))
            .IsEquivalentTo(["closed", "other_hours", "as_usual"]);
        var read = await client.JsonAsync($"branches/{other.Id()}");
        var date = read.GetProperty("schedule").GetProperty("specialDates")[0];
        await Assert
            .That((date.GetProperty("holiday").Text("key"), date.GetProperty("needsReview").GetBoolean()))
            .IsEqualTo(("labour-day", false));
    }

    [Test]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"DAY","answer":"otherHours"}""",
        400,
        "branches.holiday.hours_needed"
    )]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"DAY","answer":"closed","hours":{"kind":"allDay"}}""",
        400,
        "branches.holiday.hours_not_expected"
    )]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"DAY","answer":"asUsual, closed"}""",
        400,
        "branches.holiday.answer_unknown"
    )]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"DAY","answer":"otherHours","hours":{"kind":"closed"},"services":{"delivery":{"kind":"closed"}}}""",
        400,
        "branches.holiday.hours_needed"
    )]
    [Arguments("""{"calendar":"AR","key":"labour-day","date":"DAY"}""", 400, "platform.request")]
    [Arguments("""{"calendar":"AR","date":"DAY","answer":"closed"}""", 400, "\"field\":\"key\"")]
    [Arguments("""{"key":"labour-day","date":"DAY","answer":"closed"}""", 400, "\"field\":\"calendar\"")]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"DAY","answer":"otherHours","hours":{"kind":"shifts","shifts":[{"from":"12:00"}]}}""",
        400,
        "\"field\":\"hours.shifts[0].to\""
    )]
    [Arguments(
        """{"calendar":"AR","key":"no-such-day","date":"DAY","answer":"closed"}""",
        404,
        "branches.holiday.unknown"
    )]
    [Arguments(
        """{"calendar":"AR-66","key":"labour-day","date":"DAY","answer":"closed"}""",
        404,
        "branches.holiday.unknown"
    )]
    [Arguments(
        """{"calendar":"AR","key":"labour-day","date":"2020-05-01","answer":"closed"}""",
        404,
        "branches.holiday.unknown"
    )]
    public async Task AnswerThatCannotBe_IsRefused(string body, int status, string says)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var sent = System.Text.Json.Nodes.JsonNode.Parse(
            body.Replace("DAY", $"{LabourDay:yyyy-MM-dd}", StringComparison.Ordinal)
        )!;
        sent["branchIds"] = new System.Text.Json.Nodes.JsonArray(branch.Id().ToString());

        using var refused = await client.LoadAsync("branch-holiday-answers", sent);

        await Assert.That((int)refused.StatusCode).IsEqualTo(status);
        await Assert.That(await refused.ProblemAsync()).Contains(says);
    }

    /// <summary>The next ones with what each branch said, and what it said last year.</summary>
    [Test]
    public async Task List_TellsEachHoliday_WithTheAnswersOfThisYearAndTheLast()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (one, other) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        using var before = await AnswerAsync(client, "closed", one);
        before.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.holiday_questions SET day = day - interval '1 year' WHERE tenant_id = '{business}'"
        );
        using var now = await AnswerAsync(client, "asUsual", other);
        now.EnsureSuccessStatusCode();

        var listed = await client.JsonAsync($"branch-holidays?until={LabourDay.AddDays(30):yyyy-MM-dd}");

        var holidays = listed.GetProperty("holidays").EnumerateArray().ToList();
        var labourDay = holidays.Single(holiday => holiday.Text("key") is "labour-day");
        await Assert
            .That((labourDay.GetProperty("isDayOff").GetBoolean(), labourDay.GetProperty("isAsked").GetBoolean()))
            .IsEqualTo((true, true));
        await Assert.That(Said(labourDay, one)).IsEqualTo((null, "closed"));
        await Assert.That(Said(labourDay, other)).IsEqualTo(("asUsual", null));
        await Assert.That(holidays.Select(holiday => holiday.Text("date"))).IsInOrder();
        await Assert
            .That(
                holidays.Any(holiday =>
                    holiday.Text("key").StartsWith("passover", StringComparison.Ordinal)
                    && !holiday.GetProperty("isAsked").GetBoolean()
                )
            )
            .IsTrue();
        await Assert.That(listed.GetProperty("missingCalendars").GetRawText()).DoesNotContain($"AR/{Year}");
    }

    /// <summary>
    /// The names are read in more languages than the system speaks, and each answer that says one tells which it is.
    /// </summary>
    [Test]
    [Arguments("branch-holidays?until=DAY")]
    [Arguments("branches/ID")]
    [Arguments("branches/ID/opening?at=DAYT12:30")]
    public async Task NameOfAHoliday_IsInTheLanguageThatTheAnswerSays(string path)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-10));
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");

        using var read = await client.GetAsync(
            BranchSteps.At(
                path.Replace("DAY", $"{LabourDay:yyyy-MM-dd}", StringComparison.Ordinal)
                    .Replace("ID", $"{branch.Id()}", StringComparison.Ordinal)
            )
        );

        await Assert.That(read.Content.Headers.ContentLanguage).IsEquivalentTo(["fr"]);
        await Assert.That(await read.Content.ReadAsStringAsync()).Contains("Fête du Travail");
    }

    [Test]
    [Arguments("2020-01-01")]
    [Arguments("9999-12-31")]
    [Arguments("tomorrow")]
    public async Task List_IsOfAYearAtMost(string until)
    {
        using var client = app.Owner(await app.NewTenantAsync());

        using var refused = await client.GetAsync(BranchSteps.At($"branch-holidays?until={until}"));

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>Its old day stays as it was loaded, marked for somebody to look at, and the new one is asked.</summary>
    [Test]
    public async Task HolidayThatMoves_ChangesNoHours_AndIsAskedAgain()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var answered = await AnswerAsync(client, "closed", branch);
        answered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.holiday_questions SET day = day + 2 WHERE tenant_id = '{business}';
            UPDATE branches.special_dates SET day = day + 2 WHERE tenant_id = '{business}';
            """
        );

        await AskAsync(business, LabourDay.AddDays(-15));

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var date = read.GetProperty("schedule").GetProperty("specialDates").EnumerateArray().Single();
        await Assert.That(date.Text("date")).IsEqualTo($"{LabourDay.AddDays(2):yyyy-MM-dd}");
        await Assert.That(date.GetProperty("hours").Text("kind")).IsEqualTo("closed");
        await Assert.That(date.GetProperty("needsReview").GetBoolean()).IsTrue();
        await Assert
            .That((await ToldAsync(business, "asked")).Single().Text("date"))
            .IsEqualTo($"{LabourDay:yyyy-MM-dd}");
        await Assert.That(read.GetProperty("pendingHolidays")[0].Text("date")).IsEqualTo($"{LabourDay:yyyy-MM-dd}");
    }

    /// <summary>A decree moved it and another one took that back: there is nothing to look at any more.</summary>
    [Test]
    public async Task HolidayThatCameBack_TakesTheMarkAway()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var answered = await AnswerAsync(client, "closed", branch);
        answered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.holiday_questions SET is_gone = true WHERE tenant_id = '{business}';
            UPDATE branches.special_dates SET needs_review = true WHERE tenant_id = '{business}';
            """
        );

        await AskAsync(business, LabourDay.AddDays(-15));

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var date = read.GetProperty("schedule").GetProperty("specialDates").EnumerateArray().Single();
        await Assert.That(date.GetProperty("needsReview").GetBoolean()).IsFalse();
    }

    /// <summary>
    /// The one of this year was asked and moved, and so was the one of last year. What it did last year is still what
    /// it did.
    /// </summary>
    [Test]
    public async Task LastYear_IsTold_ThoughTheOneOfThisYearMoved()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var before = await AnswerAsync(client, "closed", branch);
        before.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.holiday_questions SET day = day - interval '1 year' WHERE tenant_id = '{business}';
            DELETE FROM branches.special_dates WHERE tenant_id = '{business}';
            INSERT INTO branches.holiday_questions
                (id, tenant_id, calendar, holiday_key, day, is_gone, created_at, created_by, modified_at, modified_by, version)
                SELECT gen_random_uuid(), tenant_id, calendar, holiday_key, day + 2, true, now(), 'test', now(), 'test', 1
                FROM branches.holiday_questions WHERE tenant_id = '{business}';
            """
        );
        await AskAsync(business, LabourDay.AddDays(-15));
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.holiday_questions SET day = day - 2, is_gone = true WHERE tenant_id = '{business}' AND day = '{LabourDay:yyyy-MM-dd}'"
        );

        var listed = await client.JsonAsync($"branch-holidays?until={LabourDay.AddDays(30):yyyy-MM-dd}");

        var labourDay = listed.GetProperty("holidays").EnumerateArray().Single(one => one.Text("key") is "labour-day");
        await Assert.That(Said(labourDay, branch)).IsEqualTo((null, "closed"));
    }

    /// <summary>Nobody closes for the holiday of another province.</summary>
    [Test]
    public async Task HolidayOfAPlace_IsAnsweredOnlyByItsBranches()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var here = await client.WorkingAsync("Buenos Aires");
        using var created = await client.CreateAsync("Salta", locality: Salta);
        var there = await created.JsonAsync();

        using var answered = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR-66",
                key = "battle-of-salta",
                date = new DateOnly(Year, 2, 20),
                branchIds = new[] { here.Id(), there.GetProperty("id").GetGuid() },
                answer = "closed",
            }
        );

        var results = await answered.JsonAsync();
        await Assert.That(results.Line("results", "outcome")).IsEqualTo("refused loaded");
        await Assert.That(results.GetRawText()).Contains("branches.holiday.unknown");
    }

    /// <summary>Two owners answer at once for their branches, and none is lost.</summary>
    [Test]
    public async Task ManyWhoAnswerAtOnce_AreAllHeard()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        List<JsonElement> branches = [];
        for (var index = 0; index < 5; index++)
            branches.Add(await client.WorkingAsync($"Sucursal {index}"));

        var answers = await Task.WhenAll(branches.Select(branch => AnswerAsync(client, "closed", branch)));

        await Assert.That(answers.All(answer => answer.StatusCode is HttpStatusCode.OK)).IsTrue();
        await Assert.That(await ToldAsync(business, "answered")).Count().IsEqualTo(5);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.holiday_questions WHERE tenant_id = '{business}'"
                )
            )
            .IsEqualTo(1);
        foreach (var answer in answers)
            answer.Dispose();
    }

    private static async Task<HttpResponseMessage> CloseByHandAsync(
        HttpClient client,
        JsonElement branch,
        bool isInAGroup
    )
    {
        var hours = new { kind = "closed" };
        if (isInAGroup)
            return await client.LoadAsync(
                "branch-special-dates",
                new
                {
                    branchIds = new[] { branch.Id() },
                    date = LabourDay,
                    hours,
                }
            );

        var read = await client.JsonAsync($"branches/{branch.Id()}");
        return await client.PutAsync(read, $"special-dates/{LabourDay:yyyy-MM-dd}", new { hours });
    }

    private static (string? Now, string? LastYear) Said(JsonElement holiday, JsonElement branch)
    {
        var said = holiday
            .GetProperty("branches")
            .EnumerateArray()
            .Single(one => one.GetProperty("branchId").GetGuid() == branch.Id());
        return (said.GetProperty("answer").GetString(), said.GetProperty("lastYear").GetString());
    }

    private static IEnumerable<Guid> Ids(JsonElement told) =>
        told.GetProperty("branchIds").EnumerateArray().Select(id => id.GetGuid());

    private static async Task<JsonElement> OpeningAsync(HttpClient client, JsonElement branch) =>
        (await client.JsonAsync($"branches/{branch.Id()}/opening?at={LabourDay:yyyy-MM-dd}T12:30")).GetProperty(
            "opening"
        );

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client,
        string answer,
        params JsonElement[] branches
    ) => AnswerAsync(client, answer, branches, hours: null, services: null);

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client,
        string answer,
        JsonElement[] branches,
        object? hours,
        object? services
    ) =>
        client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "labour-day",
                date = LabourDay,
                branchIds = branches.Select(branch => branch.Id()),
                answer,
                hours,
                services,
            }
        );

    /// <summary>The job of one business, on the noon of a day.</summary>
    private async Task AskAsync(TenantId business, DateOnly day)
    {
        var asked = await app.SystemFor(business)
            .SendAsync<AskHolidays, Result>(new(new DateTimeOffset(day, new(15, 0), TimeSpan.Zero)));
        await Assert.That(asked.Value!.IsFailure ? asked.Value.Error.Code : null).IsNull();
    }

    /// <summary>What other modules heard of the holidays of a business, the first one first.</summary>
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
