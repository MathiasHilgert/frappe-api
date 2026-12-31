using System.Text.Json;
using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// A branch is closed for good, opened again and put in service while a holiday of the whole country is five days away.
/// Its closure ended what others had heard of it, so they hear all of it again.
/// </summary>
[ClassDataSource<NearHolidaysApp>(Shared = SharedType.PerClass)]
public sealed class RelaunchedNearAHolidayTests(NearHolidaysApp app)
{
    /// <summary>It was asked and nobody answered: it is asked again at once, and once.</summary>
    [Test]
    public async Task BranchThatDidNotAnswer_IsAskedAgain_WhenItIsPutInServiceAgain()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        var before = await ToldAsync(business, "asked");

        await CloseAndLaunchAsync(client, branch);
        var asked = await ToldAsync(business, "asked");
        await AskAsync(business, days: 0);
        var later = await ToldAsync(business, "asked");

        await Assert.That(before).IsEqualTo($"near-country {branch.Id()} False");
        await Assert.That(asked).IsEqualTo($"{before} | {before}");
        await Assert.That(later).IsEqualTo(asked);
    }

    /// <summary>What it had answered is told, and it is not asked.</summary>
    [Test]
    [Arguments("asUsual")]
    [Arguments("closed")]
    public async Task BranchThatAnswered_IsNotAskedAgain(string answer)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        await AnswerAsync(client, answer, branch);

        await CloseAndLaunchAsync(client, branch);

        await Assert.That((await ToldAsync(business, "asked")).Split('|')).Count().IsEqualTo(1);
        await Assert.That((await ToldAsync(business, "answered")).Split('|')).Count().IsEqualTo(2);
    }

    /// <summary>It answered while it was in preparation for the first time.</summary>
    [Test]
    [Arguments("asUsual")]
    [Arguments("closed")]
    public async Task BranchThatAnsweredInPreparation_IsNotAsked(string answer)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var ready = await client.ReadyAsync(await client.NewAsync());
        await AnswerAsync(client, answer, ready);
        var before = await ToldAsync(business, "answered");

        await ActAsync(client, ready, "launch");

        await Assert.That((before, await ToldAsync(business, "asked"))).IsEqualTo((string.Empty, string.Empty));
        await Assert.That((await ToldAsync(business, "answered")).Split('|')).Count().IsEqualTo(1);
    }

    /// <summary>It answered "closed", and the day was taken away while it did not work.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task BranchWhoseAnswerWasTakenAwayInPreparation_IsAsked(bool wasAskedBefore)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = wasAskedBefore ? await client.WorkingAsync() : await client.ReadyAsync(await client.NewAsync());
        await AnswerAsync(client, "closed", branch);
        if (wasAskedBefore)
        {
            await ActAsync(client, branch, "closure", new { reason = "sold" });
            await ActAsync(client, branch, "reopening", new { });
        }

        await ClearAsync(client, branch);
        await ActAsync(client, branch, "launch");

        await Assert.That((await ToldAsync(business, "asked")).Split('|')).Count().IsEqualTo(wasAskedBefore ? 2 : 1);
    }

    /// <summary>
    /// Somebody loaded the day, or answered it, so nobody waited for it, and took it away: it is a holiday that nobody
    /// said anything of, and its hours are not confirmed from then on. It is asked again when it had answered: who did
    /// not is still asked.
    /// </summary>
    [Test]
    [Arguments(false, 1)]
    [Arguments(true, 2)]
    public async Task BranchWhoseDayWasLoadedAndTakenAway_WaitsAtOnce(bool isAnswered, int times)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        if (isAnswered)
            await AnswerAsync(client, "closed", branch);
        else
            await CloseByHandAsync(client, branch);

        await AskAsync(business, days: 0);
        var known = await ToldAsync(business, "asked");
        await ClearAsync(client, branch);
        var waiting = await PendingAsync(client, branch);
        var asked = await ToldAsync(business, "asked");
        await AskAsync(business, days: 0);

        await Assert.That(known.Split('|')).Count().IsEqualTo(1);
        await Assert.That(asked.Split('|')).Count().IsEqualTo(times);
        await Assert.That(await ToldAsync(business, "asked")).IsEqualTo(asked);
        await Assert.That(waiting).IsEqualTo("near-country");
    }

    /// <summary>
    /// Two holidays of one day: closing for one answered the day, and "as usual" after leaves the other with no answer.
    /// </summary>
    [Test]
    public async Task OtherHolidayOfTheDay_WaitsAtOnce_WhenTheDayIsAsUsualAgain()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync(locality: "AR-50007010");
        var before = await PendingAsync(client, branch);
        await AnswerAsync(client, "closed", branch);

        await AnswerAsync(client, "asUsual", branch);

        await Assert.That(before).IsEqualTo("near-country near-mendoza");
        await Assert.That(await PendingAsync(client, branch)).IsEqualTo("near-mendoza");
    }

    private static async Task<string> PendingAsync(HttpClient client, JsonElement branch) =>
        (await client.JsonAsync($"branches/{branch.Id()}")).Line("pendingHolidays", "key");

    private static async Task CloseAndLaunchAsync(HttpClient client, JsonElement branch)
    {
        await ActAsync(client, branch, "closure", new { reason = "sold" });
        await ActAsync(client, branch, "reopening", new { });
        await ActAsync(client, branch, "launch");
    }

    private static async Task ActAsync(HttpClient client, JsonElement branch, string path, object? body = null)
    {
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var done = await client.ActAsync(HttpMethod.Post, read, path, body);
        await Assert.That(done.IsSuccessStatusCode).IsTrue().Because($"{path}: {await done.ProblemAsync()}");
    }

    private async Task CloseByHandAsync(HttpClient client, JsonElement branch)
    {
        using var loaded = await client.PutAsync(
            branch,
            $"special-dates/{app.OfTheCountry:yyyy-MM-dd}",
            new { hours = new { kind = "closed" } }
        );
        loaded.EnsureSuccessStatusCode();
    }

    private async Task ClearAsync(HttpClient client, JsonElement branch)
    {
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        using var done = await client.ClearAsync(read, $"special-dates/{app.OfTheCountry:yyyy-MM-dd}");
        await Assert.That(done.IsSuccessStatusCode).IsTrue().Because(await done.ProblemAsync());
    }

    private async Task AnswerAsync(HttpClient client, string answer, JsonElement branch)
    {
        using var done = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "near-country",
                date = app.OfTheCountry,
                branchIds = new[] { branch.Id() },
                answer,
            }
        );
        await Assert.That((await done.JsonAsync()).Line("results", "outcome")).IsEqualTo("loaded");
    }

    private async Task AskAsync(TenantId business, int days)
    {
        var asked = await app.SystemFor(business)
            .SendAsync<AskHolidays, Result>(new(TimeProvider.System.GetUtcNow().AddDays(days)));
        await Assert.That(asked.Value!.IsFailure ? asked.Value.Error.Code : null).IsNull();
    }

    /// <summary>Each message in order: the holiday, its branches and whether it is a reminder.</summary>
    private async Task<string> ToldAsync(TenantId business, string what)
    {
        var told = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT coalesce(json_agg(payload::json ORDER BY id), '[]')::text FROM branches.outbox_messages
            WHERE tenant_id = '{business}' AND subject = 'frappe.branches.holiday.{what}.v1'
            """
        );
        Func<JsonElement, string> line = string.Equals(what, "asked", StringComparison.Ordinal) ? Asked : Answered;
        return string.Join(" | ", JsonSerializer.Deserialize<JsonElement>(told!).EnumerateArray().Select(line));

        static string Asked(JsonElement one) =>
            $"{one.Text("key")} {one.Line("branchIds")} {one.GetProperty("isReminder").GetBoolean()}";

        static string Answered(JsonElement one) => $"{one.Text("key")} {one.Text("answer")}";
    }
}
