using System.Net;
using Frappe.Branches.Application.Branches.SettleBranches;
using Frappe.Branches.Application.Descriptions.KeepTranslations;
using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Statements;

/// <summary>
/// What each route asks the database is a number that a test holds, and what it asks goes through an index.
/// </summary>
[ClassDataSource<CrowdedApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(BranchStatementTests))]
public sealed class BranchStatementTests(CrowdedApp app)
{
    private static readonly DateOnly LabourDay = new(TimeProvider.System.GetUtcNow().Year + 1, 5, 1);

    [Test]
    public async Task Creating_AsksNoMoreThanItSays()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync("First");
        using var recorder = new StatementRecorder();

        using var created = await client.CreateAsync("Second");

        // Its type, its turn, the ones whose last day ended, how many there are and the save. One more is of Geo:
        // the city, with what follows from being in it.
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(5);
        await Assert.That(recorder.Statements).Count().IsEqualTo(6);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
    }

    /// <summary>
    /// The other one is held with its schedule, and the five lists of this and its tags are read once they are: whatever it
    /// has loaded. Then its type, besides what any creation asks.
    /// </summary>
    [Test]
    public async Task Copying_ReadsTheOtherOneOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var other = await client.WorkingAsync("First");
        using var recorder = new StatementRecorder();

        using var copied = await client.PostOnceAsync(
            "branches",
            new
            {
                name = "Second",
                locality = BranchSteps.BuenosAires,
                copyFrom = other.Id(),
            }
        );

        await Assert.That(copied.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(15);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
    }

    /// <summary>What a machine is told of it needs the name of its type. Its tags are one more each time.</summary>
    [Test]
    public async Task Describing_HoldsTheProfile_ReadsTheBranchAndItsType_AndSavesOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var recorder = new StatementRecorder();

        using var told = await client.EditProfileAsync(branch, new { description = "Un patio con parra" });
        var telling = recorder.Statements.Count;
        recorder.Clear();
        await client.JsonAsync($"branches/{branch.Id()}/description");

        await Assert.That(told.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((telling, recorder.Statements.Count)).IsEqualTo((5, 2));
        await AssertIsIndexedAsync(business, recorder.Statements);
    }

    /// <summary>
    /// The answers of every language come at once: each one waits for its turn, and none has to be sent again.
    /// </summary>
    [Test]
    public async Task AnswerOfAMachine_HoldsTheProfile()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var told = await client.EditProfileAsync(branch, new { description = "Un patio con parra" });
        told.EnsureSuccessStatusCode();
        using var recorder = new StatementRecorder();

        var kept = await app.SystemFor(business)
            .SendAsync<KeepTranslations, Result>(
                new(new(branch.Id()), [new(Locale.Create("en").Value, "A yard", "x")])
            );

        await Assert.That(kept.Value!.IsSuccess).IsTrue();
        await Assert.That(recorder.Statements[0].Text).Contains("branch_profiles").And.Contains("FOR NO KEY UPDATE");
    }

    [Test]
    public async Task Reading_AsksTheSame_ForOneAndForAList()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync("First");
        foreach (var name in new[] { "Second", "Third", "Fourth" })
            await client.NewAsync(name);

        using var recorder = new StatementRecorder();
        await client.JsonAsync($"branches/{branch.Id()}");
        var one = recorder.Statements.ToList();
        recorder.Clear();
        await client.JsonAsync("branches");
        var many = recorder.Statements.ToList();

        // The branches with their schedules, the five lists of these, their tags, and the names of their cities to Geo. One alone
        // says the holidays that wait for it too, and a list asks first whose last day may have ended.
        await Assert.That(one).Count().IsEqualTo(9);
        await Assert.That(many).Count().IsEqualTo(9);
        await AssertIsIndexedAsync(business, [.. one, .. many]);
    }

    /// <summary>
    /// The ones on their last day, and the ones that ended and nobody wrote down, are read with the five lists of their
    /// schedules to ask each whether it ended: once for all of them.
    /// </summary>
    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task Listing_OnALastDay_AsksSixMore_ForOneOrForMany(int ending)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        foreach (var name in new[] { "First", "Second", "Third", "Fourth" })
            await client.WorkingAsync(name);

        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.branches SET last_day = current_date - 1, closing_reason = 'sold'
            WHERE id IN (SELECT id FROM branches.branches WHERE tenant_id = '{business}' LIMIT {ending})
            """
        );
        using var recorder = new StatementRecorder();

        await client.JsonAsync("branches");

        await Assert.That(recorder.Statements).Count().IsEqualTo(9 + 6);
        await AssertIsIndexedAsync(business, recorder.Statements);
    }

    /// <summary>
    /// Whoever takes another name looks first for the branches whose last day ended, and whoever deletes holds the row
    /// of the business.
    /// </summary>
    [Test]
    public async Task EditingAndDeleting_ReadIt_AndSaveOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var recorder = new StatementRecorder();

        using var edited = await client.EditAsync(branch, new { name = "Belgrano" });
        var renaming = recorder.Statements.Count;
        var renamed = await client.JsonAsync($"branches/{branch.Id()}");
        recorder.Clear();
        using var written = await client.EditAsync(renamed, new { name = "BELGRANO" });
        var editing = recorder.Statements.Count;
        recorder.Clear();
        using var deleted = await client.ChangeAsync(HttpMethod.Delete, branch, version: 3);

        await Assert
            .That((edited.StatusCode, written.StatusCode, deleted.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert.That((renaming, editing, recorder.Statements.Count)).IsEqualTo((3, 2, 5));
    }

    [Test]
    public async Task PuttingItSomewhere_ReadsItsType_HoldsItsSchedule_AndSavesOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var recorder = new StatementRecorder();

        using var set = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            new
            {
                locality = "AR-14014010",
                street = "Colón",
                number = "100",
                foundBy = "byHand",
            }
        );

        // The roster, the branch, its type, its schedule held and read with its five lists, what was answered of the
        // holidays since it goes to another city, and the save. The rest is of Geo.
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(12);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(one => one.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Hours_AreHeldAndSavedOnce_AndAnOpeningAsksTheSameForAnyMoment()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var recorder = new StatementRecorder();

        using var set = await client.PutAsync(branch, "hours", BranchSteps.Palermo());
        var setting = recorder.Statements.ToList();
        recorder.Clear();
        await client.JsonAsync($"branches/{branch.Id()}/opening?at=2027-06-29T10:00");
        var asking = recorder.Statements.ToList();

        // The schedule is held, and read once it is, with one more for each of its lists: rules, dates, periods, stops
        // and what was changed at the moment. Then its branch, and the save. An opening is the branch with its
        // schedule, and those five lists.
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((setting.Count, asking.Count)).IsEqualTo((9, 7));
        await AssertIsIndexedAsync(
            business,
            [.. setting.Where(one => one.Text.StartsWith("SELECT", StringComparison.Ordinal)), .. asking]
        );
    }

    [Test]
    public async Task Launching_HoldsTheBranchAndItsSchedule_AndSavesOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.ReadyAsync(await client.NewAsync());
        using var recorder = new StatementRecorder();

        using var launched = await client.ActAsync(HttpMethod.Post, branch, "launch");

        // The row of the business and what it answered of the holidays ahead, the branch held, its profile held and
        // its tags, its schedule held and read with its five lists, its type, and the save of the three.
        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(14);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(one => one.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    /// <summary>
    /// The row of the business and what it answered of that day, holding them, five for the schedules with their lists,
    /// one for the branches, and one save for all.
    /// </summary>
    [Test]
    [Arguments(1)]
    [Arguments(6)]
    public async Task Group_AsksTheSame_ForOneBranchOrForMany(int count)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        List<Guid> branchIds = [];
        for (var index = 0; index < count; index++)
            branchIds.Add((await client.NewAsync($"Sucursal {index}")).Id());

        var today = (await client.JsonAsync($"branches/{branchIds[0]}")).Today();
        using var recorder = new StatementRecorder();

        using var loaded = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds,
                date = today.AddDays(3),
                hours = new { kind = "closed" },
            }
        );

        await Assert.That(loaded.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(11);
    }

    /// <summary>
    /// The row of the business, held; the ones that end, held; all of them with their schedules at once; the ones that
    /// may need something; and one save.
    /// </summary>
    [Test]
    [Arguments(1)]
    [Arguments(5)]
    public async Task LastDays_AreWrittenDown_AskingTheSameForOneOrForMany(int count)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        for (var index = 0; index < count; index++)
        {
            var id = (await client.NewAsync($"Sucursal {index}")).Id();
            await app.LaunchAsync(id);
            await app.ExecuteAsOwnerAsync(
                $"UPDATE branches.branches SET last_day = current_date - 3, closing_reason = 'sold' WHERE id = '{id}'"
            );
        }

        using var recorder = new StatementRecorder();
        var settled = await app.SystemFor(business)
            .SendAsync<SettleBranches, Result>(new(TimeProvider.System.GetUtcNow()));

        await Assert.That(settled.Value!.IsSuccess).IsTrue();
        await Assert.That(OfBranches(recorder).Count(IsRead)).IsEqualTo(9);
        await AssertIsIndexedAsync(business, OfBranches(recorder).Where(IsRead));
    }

    /// <summary>
    /// The branches with their schedules and their five lists, what was answered, and three of Geo. The job asks the
    /// same, besides holding the row of the business, before anything: no branch is created nor deleted while it reads
    /// them.
    /// </summary>
    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task Holidays_AskTheSame_ForOneCityOrForMany(int cities)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await WorkInAsync(client, cities);
        using var recorder = new StatementRecorder();

        await client.JsonAsync("branch-holidays");
        var listing = recorder.Statements.ToList();
        recorder.Clear();
        await AskAsync(business);
        var asking = recorder.Statements.Where(one => IsOf(one, "branches.") || IsOf(one, "geo.")).ToList();

        await Assert.That(listing).Count().IsEqualTo(10);
        await Assert.That(asking[0].Text).Contains("branches.rosters");
        await Assert.That(asking.Count(IsRead)).IsEqualTo(11);
        await AssertIsIndexedAsync(business, OfBranches(listing).Concat(OfBranches(asking)).Where(IsRead));
    }

    /// <summary>One more than with nothing that waits: what it is called.</summary>
    [Test]
    public async Task HolidayThatWaits_CostsOneMore()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var id = (await client.WorkingAsync()).Id();
        await AskAsync(business);
        using var recorder = new StatementRecorder();

        var read = await client.JsonAsync($"branches/{id}");
        var reading = recorder.Statements.Count;
        recorder.Clear();
        await client.JsonAsync($"branches/{id}/opening?at={LabourDay:yyyy-MM-dd}T10:00");

        await Assert.That(read.GetProperty("pendingHolidays").GetArrayLength()).IsGreaterThan(0);
        await Assert.That((reading, recorder.Statements.Count)).IsEqualTo((10, 8));
    }

    /// <summary>
    /// Whose last day may have ended, the branches with their schedules, the five lists of these and their tags,
    /// whatever the size of the page.
    /// </summary>
    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task ReaderThatStarts_AsksTheSame_ForOneOrForMany(int limit)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        foreach (var name in new[] { "First", "Second", "Third", "Fourth" })
            await client.WorkingAsync(name);

        using var recorder = new StatementRecorder();
        var page = await app.AskAsync(business, (branches, token) => branches.ListAsync(after: null, limit, token));

        await Assert.That(page.Value.Branches).Count().IsEqualTo(limit);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(8);
        await AssertIsIndexedAsync(business, OfBranches(recorder));
    }

    [Test]
    public async Task Options_AreAskedToTheDatabaseOnce()
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        await client.JsonAsync("v1/branch-options");
        using var recorder = new StatementRecorder();

        await client.JsonAsync("v1/branch-options");

        await Assert.That(recorder.Statements).IsEmpty();
    }

    private static List<Statement> OfBranches(StatementRecorder recorder) => OfBranches(recorder.Statements);

    private static List<Statement> OfBranches(IEnumerable<Statement> statements) =>
        [.. statements.Where(one => IsOf(one, "branches."))];

    private static bool IsOf(Statement one, string schema) => one.Text.Contains(schema, StringComparison.Ordinal);

    private static bool IsRead(Statement one) =>
        one.Text.StartsWith("SELECT", StringComparison.Ordinal)
        || one.Text.StartsWith("WITH", StringComparison.Ordinal);

    /// <summary>A branch in service in each of some cities.</summary>
    private static async Task WorkInAsync(HttpClient client, int cities)
    {
        string[] places = [BranchSteps.BuenosAires, "AR-66028050", "AR-14014010"];
        foreach (var place in places[..cities])
            await client.WorkingAsync($"En {place}", place);
    }

    /// <summary>The job, fifteen days before the first of May.</summary>
    private async Task AskAsync(TenantId business)
    {
        var asked = await app.SystemFor(business)
            .SendAsync<AskHolidays, Result>(new(new DateTimeOffset(LabourDay.AddDays(-15), new(15, 0), TimeSpan.Zero)));
        await Assert.That(asked.Value!.IsSuccess).IsTrue();
    }

    /// <summary>
    /// PostgreSQL reads a table with nothing in it whole, whatever its indexes are. So there is another branch with
    /// many dates and many pauses, and it knows how many.
    /// </summary>
    private async Task FillAsync()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.special_dates (schedule_id, tenant_id, day, hours)
            SELECT id, tenant_id, date '2000-01-01' + n, jsonb_build_object('day', 'closed', 'services', jsonb_build_object())
            FROM branches.schedules, generate_series(1, 5000) AS n WHERE id = '{branch.Id()}';
            INSERT INTO branches.live_changes (id, schedule_id, tenant_id, is_open, starts_at, ends_at)
            SELECT gen_random_uuid(), id, tenant_id, false, now() - interval '9 days', now() - interval '8 days'
            FROM branches.schedules, generate_series(1, 5000) AS n WHERE id = '{branch.Id()}';
            INSERT INTO branches.periods (id, schedule_id, tenant_id, first_day, final_day)
            SELECT gen_random_uuid(), id, tenant_id, date '2000-01-01' + n, date '2000-01-01' + n
            FROM branches.schedules, generate_series(1, 5000) AS n WHERE id = '{branch.Id()}';
            ANALYZE branches.special_dates;
            ANALYZE branches.periods;
            ANALYZE branches.live_changes;
            """
        );
    }

    private async Task AssertIsIndexedAsync(TenantId business, IEnumerable<Statement> statements)
    {
        await FillAsync();
        foreach (var statement in statements)
        {
            var reads = await app.ReadsOfAsync(business, statement);
            // The types are a handful for everybody, and never more with more branches.
            await Assert
                .That(reads.Where(read => read is { IsWhole: true, Table: not "branches.branch_types" }))
                .IsEmpty()
                .Because(statement.Text);
        }
    }
}
