using System.Text.Json;
using Frappe.Branches.Application.Holidays.AskOneBranch;
using Frappe.Branches.IntegrationTests.Stops;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// The day of a holiday that is near was closed by something else, so nobody was asked for it. When that goes, whoever
/// opens that day is asked, and does not wait for the next run of the job.
/// </summary>
[ClassDataSource<NearHolidaysApp>(Shared = SharedType.PerClass)]
public sealed class FreedDayTests(NearHolidaysApp app)
{
    private static readonly object Closed = new { kind = "closed" };

    [Test]
    [Arguments("it is deleted")]
    [Arguments("it ends before")]
    [Arguments("it is deleted after the date under it")]
    public async Task DayThatAPeriodClosed_IsAskedFor_OnceThePeriodGoes(string what)
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.ReadyAsync(await client.NewAsync());
        var (period, date) = ($"periods/{Guid.CreateVersion7()}", $"special-dates/{Day(0)}");
        await PutAsync(client, branch, period, new { firstDay = Day(-1), lastDay = Day(1) });
        if (what is "it is deleted after the date under it")
            await PutAsync(client, branch, date, new { hours = Closed });

        await DoAsync(client, branch, HttpMethod.Post, "launch");
        var before = await PendingAsync(client, branch);

        if (what is "it is deleted after the date under it")
            await ClearAsync(client, branch, date);

        if (what is "it ends before")
            await PutAsync(client, branch, period, new { firstDay = Day(-1), lastDay = Day(-1) });
        else
            await ClearAsync(client, branch, period);

        await IsAskedAsync(client, branch);
        await Assert.That(before).IsEmpty();
    }

    [Test]
    public async Task DayAfterALastDay_IsAskedFor_OnceThatIsTakenBack()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.ReadyAsync(await client.NewAsync());
        await app.LaunchAsync(branch.Id());
        await DoAsync(client, branch, HttpMethod.Put, "last-day", new { date = Day(-1), reason = "sold" });
        var before = await PendingAsync(client, branch);

        await DoAsync(client, branch, HttpMethod.Delete, "last-day");

        await IsAskedAsync(client, branch);
        await Assert.That(before).IsEmpty();
    }

    /// <summary>It went nowhere that day, so there was nothing to confirm.</summary>
    [Test]
    public async Task DayThatATruckGoesSomewhere_IsAskedFor()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await client.NewAsync("Camión", "food_truck");
        await AddStopAsync(app.OfTheCountry.AddDays(2));
        await DoAsync(client, truck, HttpMethod.Post, "launch");
        var before = await PendingAsync(client, truck);

        await AddStopAsync(app.OfTheCountry);

        await IsAskedAsync(client, truck);
        await Assert.That(before).IsEmpty();

        async Task AddStopAsync(DateOnly day)
        {
            using var added = await client.PostAsync(truck, "stops", StopSteps.Once(day));
            await Assert.That(added.IsSuccessStatusCode).IsTrue().Because(await added.ProblemAsync());
        }
    }

    /// <summary>
    /// A change that was heard after its business was suspended asks for nothing: the job does once it is back.
    /// </summary>
    [Test]
    public async Task BusinessThatDoesNotWork_IsNotAsked()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.ReadyAsync(await client.NewAsync());
        await app.LaunchAsync(branch.Id());
        app.Businesses.Say(business, KnownBusinesses.Usual with { IsActive = false });

        await AskAsync();
        var suspended = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.holiday_answers WHERE branch_id = '{branch.Id()}'"
        );
        app.Businesses.Say(business, KnownBusinesses.Usual);
        await AskAsync();

        await Assert.That(suspended).IsEqualTo(0);
        await Assert.That(await PendingAsync(client, branch)).IsEqualTo("near-country");

        async Task AskAsync()
        {
            var asked = await app.SystemFor(business).SendAsync<AskOneBranch, Result>(new(new(branch.Id())));
            await Assert.That(asked.Value!.IsSuccess).IsTrue();
        }
    }

    private static Task IsAskedAsync(HttpClient client, JsonElement branch) =>
        FrappeApp.WaitUntilAsync(async () => await PendingAsync(client, branch) is "near-country", "it is asked");

    private static async Task<string> PendingAsync(HttpClient client, JsonElement branch) =>
        (await client.JsonAsync($"branches/{branch.Id()}")).Line("pendingHolidays", "key");

    private static async Task DoAsync(
        HttpClient client,
        JsonElement branch,
        HttpMethod method,
        string path,
        object? body = null
    )
    {
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var done = await client.ActAsync(method, read, path, body);
        await Assert.That(done.IsSuccessStatusCode).IsTrue().Because($"{path}: {await done.ProblemAsync()}");
    }

    private static async Task PutAsync(HttpClient client, JsonElement branch, string path, object body)
    {
        using var done = await client.PutAsync(await client.JsonAsync($"branches/{branch.Id()}"), path, body);
        await Assert.That(done.IsSuccessStatusCode).IsTrue().Because($"{path}: {await done.ProblemAsync()}");
    }

    private static async Task ClearAsync(HttpClient client, JsonElement branch, string path)
    {
        using var done = await client.ClearAsync(await client.JsonAsync($"branches/{branch.Id()}"), path);
        await Assert.That(done.IsSuccessStatusCode).IsTrue().Because($"{path}: {await done.ProblemAsync()}");
    }

    private string Day(int after) => $"{app.OfTheCountry.AddDays(after):yyyy-MM-dd}";
}
