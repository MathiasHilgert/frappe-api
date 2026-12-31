using System.Net;
using System.Text.Json;
using Frappe.Branches.Application.Attention.LookAtBranches;
using Frappe.Branches.Application.Branches.SettleBranches;
using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// Holidays that somebody answers while a branch moves, far ahead or in a place with only one, and what the audit says
/// of them. It has calendars of its own, since a test takes a holiday away.
/// </summary>
[ClassDataSource<HolidaysApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(HolidayEdgeTests))]
public sealed class HolidayEdgeTests(HolidaysApp app)
{
    private const string Salta = "AR-66028050";
    private const string Mendoza = "AR-50007010";

    private static readonly int Year = TimeProvider.System.GetUtcNow().Year + 1;
    private static readonly DateOnly LabourDay = new(Year, 5, 1);

    /// <summary>The day is kept in both cities, so whoever moves meanwhile is answered for where it is now.</summary>
    [Test]
    public async Task BranchThatMovesMeanwhile_IsAnsweredForItsNewCity()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var (stays, moves) = (await client.WorkingAsync("Queda"), await client.WorkingAsync("Se muda"));

        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var hold = new NpgsqlCommand(
            "SELECT 1 FROM branches.schedules WHERE id = $1 FOR UPDATE",
            connection,
            transaction
        );
        hold.Parameters.Add(new() { Value = moves.Id() });
        await hold.ExecuteNonQueryAsync();
        var moving = MoveAsync();
        using var answered = await AnswerAsync(client, "AR", "labour-day", LabourDay, "closed", stays, moves);
        await moving;

        await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await answered.ProblemAsync());
        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded loaded");

        // The answer read where the branches are, and waits for the schedule that whoever moves one of them holds.
        async Task MoveAsync()
        {
            await FrappeApp.WaitUntilAsync(
                async () =>
                    await app.ScalarAsOwnerAsync<long>(
                        """
                        SELECT count(*) FROM pg_stat_activity
                        WHERE wait_event_type = 'Lock' AND query LIKE '%branches.schedules%FOR UPDATE%'
                        """
                    ) > 0,
                "the answer that waits"
            );
            await using var move = new NpgsqlCommand(
                "UPDATE branches.branches SET locality_code = $1 WHERE id = $2",
                connection,
                transaction
            );
            move.Parameters.Add(new() { Value = Salta });
            move.Parameters.Add(new() { Value = moves.Id() });
            await move.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
    }

    /// <summary>
    /// One that is closed for good, in a province that keeps it, does not make the others fail whole: each is told its
    /// reason.
    /// </summary>
    [Test]
    public async Task BranchThatIsClosedForGood_IsToldApart_FromOneWithNoSuchHoliday()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var (here, there) = (await client.WorkingAsync("Acá"), await client.WorkingAsync("Allá", Salta));
        using var closed = await client.ActAsync(HttpMethod.Post, there, "closure", new { reason = "sold" });
        closed.EnsureSuccessStatusCode();

        using var answered = await AnswerAsync(
            client,
            "AR-66",
            "battle-of-salta",
            new(Year, 2, 20),
            "closed",
            here,
            there
        );

        await Assert.That(answered.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(await answered.ProblemAsync());
        await Assert
            .That((await answered.JsonAsync()).Line("results", "code"))
            .IsEqualTo("branches.holiday.unknown branches.branch.closed_for_good");
    }

    [Test]
    public async Task BusinessWithNoBranch_IsLeftAsItIs()
    {
        var business = await app.NewTenantAsync();

        await AskAsync(business, LabourDay.AddDays(-15));
        await app.SystemFor(business).SendAsync<SettleBranches, Result>(new(TimeProvider.System.GetUtcNow()));
        await app.SystemFor(business).SendAsync<LookAtBranches, Result>(new());
        using var client = app.Owner(business);
        using var loaded = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds = new[] { Guid.CreateVersion7() },
                date = LabourDay,
                hours = new { kind = "closed" },
            }
        );
        await Assert.That((await loaded.JsonAsync()).Line("results", "outcome")).IsEqualTo("notFound");

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.rosters WHERE tenant_id = '{business}'"
                )
            )
            .IsEqualTo(0);
    }

    /// <summary>
    /// The hours that somebody loaded for that day are not lost: that branch says so, and the others answer. Whoever
    /// says that it replaces writes over them.
    /// </summary>
    [Test]
    [Arguments("asUsual", 0)]
    [Arguments("closed", 1)]
    public async Task Answer_WhereSomebodyLoadedTheDay_IsToldApart(string answer, int dates)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var (free, busy) = (await client.WorkingAsync("Libre"), await client.WorkingAsync("Ocupada"));
        using var loaded = await client.PutAsync(
            busy,
            $"special-dates/{LabourDay:yyyy-MM-dd}",
            new { hours = new { kind = "closed" }, reason = "works" }
        );
        loaded.EnsureSuccessStatusCode();

        using var answered = await AnswerAsync(client, "AR", "labour-day", LabourDay, answer, free, busy);

        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded alreadyHasOne");
        var schedule = (await client.JsonAsync($"branches/{busy.Id()}")).GetProperty("schedule");
        await Assert.That(schedule.GetProperty("specialDates")[0].Text("reason")).IsEqualTo("works");

        using var replaced = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "labour-day",
                date = LabourDay,
                branchIds = new[] { busy.Id() },
                answer,
                replaces = true,
            }
        );
        await Assert.That((await replaced.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");
        await Assert
            .That(await AnswersAsync(busy))
            .IsEqualTo(answer is "closed" ? "labour-day closed" : "labour-day as_usual");
        var after = (await client.JsonAsync($"branches/{busy.Id()}"))
            .GetProperty("schedule")
            .GetProperty("specialDates");
        await Assert.That(after.GetArrayLength()).IsEqualTo(dates);
    }

    /// <summary>
    /// The job had read the branches when somebody answered: their answer is not taken for one whose day was changed.
    /// </summary>
    [Test]
    public async Task AnswerThatComesWhileTheJobRuns_IsKept()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-15));

        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var told = new NpgsqlCommand(
            "SELECT set_config('test.branch', $1, true), set_config('test.day', $2, true)",
            connection,
            transaction
        );
        told.Parameters.Add(new() { Value = $"{branch.Id()}" });
        told.Parameters.Add(new() { Value = $"{LabourDay:yyyy-MM-dd}" });
        await told.ExecuteNonQueryAsync();
        await using var answer = new NpgsqlCommand(
            """
            SELECT 1 FROM branches.rosters AS roster JOIN branches.branches AS branch USING (tenant_id)
                WHERE branch.id = current_setting('test.branch')::uuid FOR UPDATE OF roster;
            UPDATE branches.holiday_answers SET answer = 'closed' WHERE branch_id = current_setting('test.branch')::uuid;
            INSERT INTO branches.special_dates (schedule_id, tenant_id, day, hours, calendar, holiday_key, needs_review)
                SELECT id, tenant_id, current_setting('test.day')::date,
                    jsonb_build_object('day', 'closed', 'services', jsonb_build_object()), 'AR', 'labour-day', false
                FROM branches.schedules WHERE id = current_setting('test.branch')::uuid;
            """,
            connection,
            transaction
        );
        await answer.ExecuteNonQueryAsync();
        var asking = AskAsync(business, LabourDay.AddDays(-10));
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%branches.rosters%'"
                ) > 0,
            "the job that waits"
        );
        await transaction.CommitAsync();
        await asking;

        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT answer FROM branches.holiday_answers WHERE branch_id = '{branch.Id()}'"
                )
            )
            .IsEqualTo("closed");
    }

    /// <summary>
    /// Two holidays of one day: the hours that answer one of them take the place of the "as usual" of the other, which
    /// does not come back when they are deleted. Two that are "as usual" load nothing, and both stay.
    /// </summary>
    [Test]
    [Arguments("closed", "labour-day closed")]
    [Arguments("asUsual", "day-of-the-town as_usual, labour-day as_usual")]
    public async Task AsUsual_DoesNotComeBack_WhenAnotherHolidayOfThatDayWasAnswered(string answer, string left)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        using var usual = await AnswerAsync(client, "AR", "labour-day", LabourDay, "asUsual", branch);
        usual.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.holiday_questions SET holiday_key = 'day-of-the-town' WHERE id IN
                (SELECT question_id FROM branches.holiday_answers WHERE branch_id = '{branch.Id()}')
            """
        );

        using var answered = await AnswerAsync(client, "AR", "labour-day", LabourDay, answer, branch);
        answered.EnsureSuccessStatusCode();

        await Assert.That(await AnswersAsync(branch)).IsEqualTo(left);
    }

    /// <summary>Whoever loads the day waits for the answer that is being given, and hears it.</summary>
    [Test]
    public async Task AsUsual_ThatIsBeingSaid_IsHeardByWhoLoadsTheDay()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        await AskAsync(business, LabourDay.AddDays(-15));

        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var hold = new NpgsqlCommand(
            "SELECT 1 FROM branches.rosters WHERE tenant_id = $1 FOR UPDATE",
            connection,
            transaction
        );
        hold.Parameters.Add(new() { Value = business.Value });
        await hold.ExecuteNonQueryAsync();
        await using var answer = new NpgsqlCommand(
            "UPDATE branches.holiday_answers SET answer = 'as_usual' WHERE branch_id = $1",
            connection,
            transaction
        );
        answer.Parameters.Add(new() { Value = branch.Id() });
        await answer.ExecuteNonQueryAsync();
        var saying = CommitAsync();
        using var loaded = await client.PutAsync(
            branch,
            $"special-dates/{LabourDay:yyyy-MM-dd}",
            new { hours = new { kind = "closed" } }
        );
        await saying;

        loaded.EnsureSuccessStatusCode();
        await Assert.That(await AnswersAsync(branch)).IsEqualTo(string.Empty);

        async Task CommitAsync()
        {
            await FrappeApp.WaitUntilAsync(
                async () =>
                    await app.ScalarAsOwnerAsync<long>(
                        "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%branches.rosters%'"
                    ) > 0,
                "whoever loads the day"
            );
            await transaction.CommitAsync();
        }
    }

    /// <summary>
    /// The job reads a year. That day is beyond it, and the first of January of the same year is not.
    /// </summary>
    [Test]
    public async Task HolidayBeyondTheYearThatIsRead_DidNotMove()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var answered = await AnswerAsync(client, "AR", "labour-day", LabourDay, "closed", branch);
        answered.EnsureSuccessStatusCode();

        await AskAsync(business, LabourDay.AddYears(-1).AddDays(-10));

        await Assert.That(await IsMarkedAsync(client, branch)).IsFalse();
        await Assert.That(await IsGoneAsync(business, LabourDay)).IsFalse();
    }

    /// <summary>
    /// Mendoza keeps one holiday of its own. Its calendar is still there without it, so it is known that it is no more.
    /// </summary>
    [Test]
    public async Task OnlyHolidayOfACalendar_ThatGoesAway_IsMarked()
    {
        var saintJames = new DateOnly(Year, 7, 25);
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await WorkingAtAsync(client, "Mendoza", Mendoza);
        using var answered = await AnswerAsync(client, "AR-50", "saint-james-mendoza", saintJames, "closed", branch);
        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM geo.holidays WHERE key = 'saint-james-mendoza' AND date = '{saintJames:yyyy-MM-dd}'"
        );
        var listed = await client.JsonAsync("branch-holidays");
        await Assert.That(listed.GetProperty("missingCalendars").GetRawText()).DoesNotContain($"\"AR-50/{Year}\"");

        await AskAsync(business, saintJames.AddDays(-30));

        await Assert.That(await IsGoneAsync(business, saintJames)).IsTrue();
        await Assert.That(await IsMarkedAsync(client, branch)).IsTrue();
    }

    /// <summary>A food truck has no hours of its own on a holiday. It is told so, and it still has to answer.</summary>
    [Test]
    public async Task AnswerThatIsNotLoaded_IsNoAnswer()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.NewAsync("Camión", "food_truck");
        var branch = await client.WorkingAsync();

        using var answered = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "labour-day",
                date = LabourDay,
                branchIds = new[] { truck.Id(), branch.Id() },
                answer = "otherHours",
                hours = BranchSteps.Day("12:00-17:00"),
                services = new { delivery = new { kind = "closed" } },
            }
        );
        using var closed = await AnswerAsync(client, "AR", "labour-day", LabourDay, "closed", branch);
        var given = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.holiday_answers WHERE branch_id IN ('{truck.Id()}', '{branch.Id()}')"
        );

        await Assert.That((await answered.JsonAsync()).Line("results", "outcome")).IsEqualTo("refused loaded");
        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(given).IsEqualTo(1);
    }

    /// <summary>A year later, whoever reads that somebody answered has to know what for.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task AuditOfAnAnswer_SaysWhichHolidayItWas(bool isAskedBefore)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        if (isAskedBefore)
            await AskAsync(business, LabourDay.AddDays(-10));

        using var answered = await AnswerAsync(client, "AR", "labour-day", LabourDay, "asUsual", branch);
        answered.EnsureSuccessStatusCode();

        var told = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT concat_ws(' ', target.change, target.name, target.fields::text)
            FROM platform.audit_targets AS target
            WHERE target.tenant_id = '{business}' AND target.type = 'branches.holiday_question'
            ORDER BY target.occurred_at DESC LIMIT 1
            """
        );
        await Assert.That(told).Contains("labour-day");

        // With nobody asked before, this is all there is of the question.
        if (!isAskedBefore)
            await Assert.That(told).Contains("\"AR\"").And.Contains($"{Year}");
    }

    private static async Task<JsonElement> WorkingAtAsync(HttpClient client, string name, string locality)
    {
        var branch = await client.WorkingAsync(name);
        if (locality is BranchSteps.BuenosAires)
            return branch;

        using var moved = await client.ActAsync(
            HttpMethod.Post,
            branch,
            "relocation",
            new
            {
                locality,
                street = "San Martín",
                number = "100",
                foundBy = "byHand",
            }
        );
        moved.EnsureSuccessStatusCode();
        return await client.JsonAsync($"branches/{branch.Id()}");
    }

    private static async Task<bool> IsMarkedAsync(HttpClient client, JsonElement branch) =>
        (await client.JsonAsync($"branches/{branch.Id()}"))
            .GetProperty("schedule")
            .GetProperty("specialDates")
            .EnumerateArray()
            .Single()
            .GetProperty("needsReview")
            .GetBoolean();

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client,
        string calendar,
        string key,
        DateOnly date,
        string answer,
        params JsonElement[] branches
    ) =>
        client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar,
                key,
                date,
                branchIds = branches.Select(branch => branch.Id()),
                answer,
            }
        );

    private Task<bool> IsGoneAsync(TenantId business, DateOnly day) =>
        app.ScalarAsOwnerAsync<bool>(
            $"SELECT is_gone FROM branches.holiday_questions WHERE tenant_id = '{business}' AND day = '{day:yyyy-MM-dd}'"
        );

    /// <summary>The job of one business, on the noon of a day.</summary>
    private async Task AskAsync(TenantId business, DateOnly day)
    {
        var asked = await app.SystemFor(business)
            .SendAsync<AskHolidays, Result>(new(new DateTimeOffset(day, new(15, 0), TimeSpan.Zero)));
        await Assert.That(asked.Value!.IsFailure ? asked.Value.Error.Code : null).IsNull();
    }

    private Task<string?> AnswersAsync(JsonElement branch) =>
        app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT coalesce(string_agg(question.holiday_key || ' ' || reply.answer, ', ' ORDER BY question.holiday_key), '')
            FROM branches.holiday_answers AS reply JOIN branches.holiday_questions AS question ON question.id = reply.question_id
            WHERE reply.branch_id = '{branch.Id()}'
            """
        );
}
