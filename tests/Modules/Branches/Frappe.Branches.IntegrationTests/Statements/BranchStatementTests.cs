using System.Net;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Statements;

/// <summary>What each route asks the database is a number that a test holds, and what it asks goes through an index.</summary>
[ClassDataSource<CrowdedApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(BranchStatementTests))]
public sealed class BranchStatementTests(CrowdedApp app)
{
    [Test]
    public async Task Creating_AsksNoMoreThanItSays()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.NewAsync("First");
        using var recorder = new StatementRecorder();

        using var created = await client.CreateAsync("Second");

        // Its type, its turn, how many there are and the save. Six more are of Geo: the city, what it is in and its country.
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(4);
        await Assert.That(recorder.Statements).Count().IsEqualTo(10);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(statement => !statement.Text.Contains("INSERT", StringComparison.Ordinal))
        );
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

        // The branches with their schedules, and the names of their cities to Geo.
        await Assert.That(one).Count().IsEqualTo(2);
        await Assert.That(many).Count().IsEqualTo(2);
        await AssertIsIndexedAsync(business, [.. one, .. many]);
    }

    [Test]
    public async Task EditingAndDeleting_ReadIt_AndSaveOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();
        using var recorder = new StatementRecorder();

        using var edited = await client.EditAsync(branch, new { name = "Belgrano" });
        var editing = recorder.Statements.Count;
        recorder.Clear();
        using var deleted = await client.ChangeAsync(HttpMethod.Delete, branch, version: 2);

        await Assert
            .That((edited.StatusCode, deleted.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert.That((editing, recorder.Statements.Count)).IsEqualTo((2, 2));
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

        // The branch, its type, its schedule held and read, and the save. The rest is of Geo, as for a new one.
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(5);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(one => one.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
    }

    [Test]
    public async Task Hours_AreHeldAndSavedOnce_AndAnOpeningIsOneQuestion()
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

        // The schedule is held, and read once it is: its rules are of another table. Then its branch, and the save.
        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((setting.Count, asking.Count)).IsEqualTo((4, 1));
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

        // The branch held, its schedule held and read, its type, and the save of both.
        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(OfBranches(recorder)).Count().IsEqualTo(5);
        await AssertIsIndexedAsync(
            business,
            OfBranches(recorder).Where(one => one.Text.StartsWith("SELECT", StringComparison.Ordinal))
        );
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

    private static List<Statement> OfBranches(StatementRecorder recorder) =>
        [.. recorder.Statements.Where(one => one.Text.Contains("branches.", StringComparison.Ordinal))];

    private async Task AssertIsIndexedAsync(TenantId business, IEnumerable<Statement> statements)
    {
        foreach (var statement in statements)
        {
            var reads = await app.ReadsOfAsync(business, statement);
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty().Because(statement.Text);
        }
    }
}
