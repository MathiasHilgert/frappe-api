using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>
/// What the review of the life of a branch found, over HTTP and against what others hear. The job that writes down the
/// closures visits every business, so it never runs next to these.
/// </summary>
[NotInParallel(nameof(SettleBranchesTests))]
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class LastDayPassedTests(BranchesApp app)
{
    private static readonly object Sold = new { reason = "sold" };

    /// <summary>It answers the same whether somebody wrote the closure down or not, and others hear nothing.</summary>
    [Test]
    [Arguments("PATCH", "")]
    [Arguments("PUT", "hours")]
    [Arguments("PUT", "day-end")]
    [Arguments("POST", "relocation")]
    [Arguments("POST", "address-publication")]
    [Arguments("POST", "launch")]
    [Arguments("PUT", "address")]
    [Arguments("POST", "closure")]
    [Arguments("PUT", "last-day")]
    [Arguments("DELETE", "last-day")]
    [Arguments("DELETE", "")]
    public async Task BranchWhoseLastDayPassed_AnswersAsOneClosedForGood_AndTellsNothing(string method, string path)
    {
        var written = await app.NewTenantAsync();
        var unwritten = await app.NewTenantAsync();

        var expected = await ActOnAsync(written, "closed_for_good_at = now(), closing_reason = 'sold'", method, path);
        var actual = await ActOnAsync(unwritten, "last_day = current_date - 3, closing_reason = 'sold'", method, path);

        await Assert.That(actual).IsEqualTo(expected);
    }

    /// <summary>It is always allowed, and what others hear with it is not of one that works.</summary>
    [Test]
    public async Task AddressOfABranchWhoseLastDayPassed_MayBeHidden()
    {
        var business = await app.NewTenantAsync();

        var hidden = await ActOnAsync(
            business,
            "last_day = current_date - 3, closing_reason = 'sold', is_address_public = true",
            "DELETE",
            "address-publication"
        );

        await Assert.That(hidden).StartsWith("closedForGood | 204");
        await Assert.That(hidden).DoesNotContain("in_service");
    }

    /// <summary>Whoever writes it down before the job does tells the owners as the job would.</summary>
    [Test]
    public async Task HidingItsAddress_TellsItsOwnersThatItsLastDayEnded()
    {
        var business = await app.NewTenantAsync();
        var juana = app.People.Register("Juana", "Pérez", "en");
        app.Businesses.Owned(business, juana.Id);

        await ActOnAsync(
            business,
            "last_day = current_date - 3, closing_reason = 'sold', is_address_public = true",
            "DELETE",
            "address-publication"
        );

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Mailbox.ReadAsync(juana.Email)).Count > 0,
            "the mail of the day that ended"
        );
        await Assert
            .That((await app.Mailbox.ReadAsync(juana.Email)).Single().Subject)
            .IsEqualTo("Palermo is closed for good");
    }

    [Test]
    public async Task BranchReopened_BeforeItsClosureWasWritten_WasHeardToClose()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await WorkingAsync(client);
        await SetAsync(branch, "last_day = current_date - 3, closing_reason = 'sold'");

        await DoAsync(client, branch, "reopening", new { });
        await DoAsync(client, branch, "launch");

        await Assert.That(await LifeToldAsync(business)).IsEqualTo("launched closed launched");
    }

    [Test]
    public async Task BranchReopened_AndClosedWithoutStartingAgain_IsHeardToCloseOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await WorkingAsync(client);

        await DoAsync(proven, branch, "closure", Sold);
        await DoAsync(client, branch, "reopening", new { });
        using var edited = await client.EditAsync(await ReadAsync(client, branch), new { name = "Plan secreto" });
        edited.EnsureSuccessStatusCode();
        await DoAsync(proven, branch, "closure", Sold);

        await Assert.That(await LifeToldAsync(business)).IsEqualTo("launched closed");
        await Assert.That(await ToldSinceAsync(business, 0)).DoesNotContain("Plan secreto");
    }

    /// <summary>
    /// The job writes it down at some minute of the next hour. Until then it is listed as it is read.
    /// </summary>
    [Test]
    [Arguments(-3, "Otra", "Palermo")]
    [Arguments(1, "Otra Palermo", "")]
    public async Task BranchWhoseLastDayEnded_IsListedAsClosed(int days, string expectedOpen, string expectedClosed)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var ended = await WorkingAsync(client);
        await client.NewAsync("Otra");
        await SetAsync(ended, $"last_day = current_date + ({days}), closing_reason = 'sold'");

        var open = await NamesAsync(client, "branches");
        var closed = await NamesAsync(client, "branches?closed=true");

        await Assert.That((open, closed)).IsEqualTo((expectedOpen, expectedClosed));
    }

    /// <summary>Whoever creates one writes it down first.</summary>
    [Test]
    public async Task BranchWhoseLastDayEnded_LeavesItsNameAndItsPlace_ToANewOne()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ended = await WorkingAsync(client);
        await SetAsync(ended, "last_day = current_date - 3, closing_reason = 'sold'");
        await FillAsync(business, 49);

        using var created = await client.CreateAsync("Palermo");
        using var full = await client.CreateAsync("Una más");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await full.ProblemAsync()).Contains("branches.branch.limit_reached");
        await Assert.That(await LifeToldAsync(business)).IsEqualTo("launched closed");
    }

    /// <summary>A business that was given a higher maximum may end more of them in a day than most ever have.</summary>
    [Test]
    [Arguments("created")]
    [Arguments("renamed")]
    public async Task BranchWhoseLastDayEnded_LeavesItsName_HoweverManyEndedBeforeIt(string act)
    {
        const int before = 60;
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ended = await WorkingAsync(client);
        await app.ExecuteAsOwnerAsync($"UPDATE branches.rosters SET raised_to = 100 WHERE id = '{business}'");
        var other = await client.NewAsync("Otra");
        await app.EndedLikeAsync(ended.Id(), before);
        await SetAsync(ended, "last_day = current_date - 3, closing_reason = 'sold'");

        using var taken = act is "created"
            ? await client.CreateAsync("Palermo")
            : await client.EditAsync(other, new { name = "Palermo" });

        await Assert.That(taken.IsSuccessStatusCode ? string.Empty : await taken.ProblemAsync()).IsEmpty();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.branches WHERE tenant_id = '{business}' AND closed_for_good_at IS NOT NULL"
                )
            )
            .IsEqualTo(before + 1);
    }

    /// <summary>The older of the two is written first, so each order is asked for.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task BranchWhoseLastDayEnded_LeavesItsName_ToOneThatIsRenamed(bool isEndedOlder)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (_, other) = await EndedAndOtherAsync(client, isEndedOlder);

        using var renamed = await client.EditAsync(other, new { name = "Palermo" });

        await Assert.That(await renamed.ProblemAsync()).IsEmpty();
        await Assert.That((await ReadAsync(client, other)).Text("name")).IsEqualTo("Palermo");
        await Assert.That(await LifeToldAsync(business)).IsEqualTo("launched closed");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task BranchWhoseLastDayEnded_LeavesItsName_ToOneThatIsReopened(bool isEndedOlder)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (_, other) = await EndedAndOtherAsync(client, isEndedOlder);
        await SetAsync(other, "closed_for_good_at = now(), closing_reason = 'sold'");

        using var reopened = await client.ActAsync(HttpMethod.Post, other, "reopening", new { name = "Palermo" });

        await Assert.That(await reopened.ProblemAsync()).IsEmpty();
        await Assert.That((await ReadAsync(client, other)).Text("name")).IsEqualTo("Palermo");
        await Assert.That(await LifeToldAsync(business)).IsEqualTo("launched closed");
    }

    /// <summary>Fifty is the maximum: the one that ended is one of them until somebody writes it down.</summary>
    [Test]
    [Arguments(49, true)]
    [Arguments(50, false)]
    public async Task BranchWhoseLastDayEnded_LeavesItsPlace_ToOneThatIsReopened(int others, bool isTaken)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (_, other) = await EndedAndOtherAsync(client, isEndedOlder: true);
        await SetAsync(other, "closed_for_good_at = now(), closing_reason = 'sold'");
        await FillAsync(business, others);

        using var reopened = await client.ActAsync(HttpMethod.Post, other, "reopening", new { });

        await Assert.That(reopened.IsSuccessStatusCode).IsEqualTo(isTaken);
    }

    /// <summary>
    /// What is written down of others is no change of the one that the caller read: only that one is judged.
    /// </summary>
    [Test]
    public async Task OldVersion_IsRefused_AndNothingOfTheOthersIsWrittenDown()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (ended, other) = await EndedAndOtherAsync(client, isEndedOlder: true);
        using var edited = await client.EditAsync(other, new { name = "Tercera" });
        edited.EnsureSuccessStatusCode();
        await SetAsync(ended, "closed_for_good_at = NULL");
        var before = await CountAsync(business);

        using var stale = await client.EditAsync(other, new { name = "Palermo" });

        await Assert.That(stale.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(await ToldSinceAsync(business, before)).IsEmpty();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<bool>(
                    $"SELECT closed_for_good_at IS NULL FROM branches.branches WHERE id = '{ended.Id()}'"
                )
            )
            .IsTrue();
    }

    private static async Task<string> NamesAsync(HttpClient client, string path) =>
        string.Join(
            ' ',
            (await client.JsonAsync(path)).GetProperty("items").EnumerateArray().Select(item => item.Text("name"))
        );

    private static object? BodyOf(string method, string path, JsonElement branch)
    {
        var today = DateOnly.Parse(branch.GetProperty("opening").Text("businessDay"), null);
        return (method, path) switch
        {
            ("PATCH", _) => new { name = "Otro nombre" },
            (_, "hours") => OtherHours(),
            (_, "day-end") => new { endsAt = "04:00" },
            (_, "relocation" or "address") => new
            {
                locality = BranchSteps.BuenosAires,
                street = "Gorriti",
                number = "4800",
                foundBy = "byHand",
            },
            (_, "closure") => Sold,
            ("PUT", "last-day") => new { date = today.AddDays(30), reason = "sold" },
            _ => null,
        };
    }

    private static JsonObject OtherHours()
    {
        var hours = BranchSteps.Palermo();
        hours["lastOrderMinutes"] = 45;
        return hours;
    }

    private static async Task DoAsync(HttpClient client, JsonElement branch, string path, object? body = null)
    {
        using var done = await client.ActAsync(HttpMethod.Post, await ReadAsync(client, branch), path, body);
        done.EnsureSuccessStatusCode();
    }

    private static Task<JsonElement> ReadAsync(HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");

    private static async Task<JsonElement> WorkingAsync(HttpClient client)
    {
        var ready = await client.ReadyAsync(await client.NewAsync());
        await DoAsync(client, ready, "launch");
        return await ReadAsync(client, ready);
    }

    /// <summary>"Palermo", whose last day passed and nobody wrote it down, and another one.</summary>
    private async Task<(JsonElement Ended, JsonElement Other)> EndedAndOtherAsync(HttpClient client, bool isEndedOlder)
    {
        var first = isEndedOlder ? await WorkingAsync(client) : await client.NewAsync("Otra");
        var second = isEndedOlder ? await client.NewAsync("Otra") : await WorkingAsync(client);
        var (ended, other) = isEndedOlder ? (first, second) : (second, first);
        await SetAsync(ended, "last_day = current_date - 3, closing_reason = 'sold'");
        return (ended, await ReadAsync(client, other));
    }

    /// <summary>More branches of a business, copied from one that it has.</summary>
    private Task FillAsync(TenantId business, int many) =>
        app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.branches (id, tenant_id, name, folded_name, type, offers, country, locality_code, is_address_public,
                currency,  created_at, created_by, modified_at, modified_by, version)
            SELECT gen_random_uuid(), tenant_id, 'B' || n, 'b' || n, type, offers, country, locality_code, is_address_public,
                currency,  created_at, created_by, modified_at, modified_by, version
            FROM (SELECT * FROM branches.branches WHERE tenant_id = '{business}' LIMIT 1) AS one, generate_series(1, {many}) AS n;
            {BranchSteps.ProfilesOfTheRest}
            """
        );

    /// <summary>What a branch reads as, what the act answers, and what others hear of it.</summary>
    private async Task<string> ActOnAsync(TenantId business, string facts, string method, string path)
    {
        using var client = app.ProvenOwner(business);
        var working = await WorkingAsync(client);
        await SetAsync(working, "is_address_public = false");
        await SetAsync(working, facts);
        var read = await ReadAsync(client, working);
        var before = await CountAsync(business);

        var version = (path is "hours" or "day-end" ? read.GetProperty("schedule") : read)
            .GetProperty("version")
            .GetInt64();
        using var answer = await client.ActAsync(
            new HttpMethod(method),
            read,
            path.Length == 0 ? null : path,
            BodyOf(method, path, read),
            version
        );

        var code = answer.IsSuccessStatusCode
            ? string.Empty
            : JsonSerializer.Deserialize<JsonElement>(await answer.ProblemAsync()).Text("code");
        return $"{read.Text("state")} | {(int)answer.StatusCode} {code} | {await ToldSinceAsync(business, before)}";
    }

    private Task SetAsync(JsonElement branch, string facts) =>
        app.ExecuteAsOwnerAsync($"UPDATE branches.branches SET {facts} WHERE id = '{branch.Id()}'");

    private Task<long> CountAsync(TenantId business) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND {BranchSteps.NoJob}"
        );

    private async Task<string> ToldSinceAsync(TenantId business, long skipped) =>
        await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(subject || ' ' || payload::text, ' ' ORDER BY id)
            FROM (
                SELECT * FROM branches.outbox_messages WHERE tenant_id = '{business}' AND {BranchSteps.NoJob}
                ORDER BY id OFFSET {skipped}
            ) AS told
            """
        ) ?? string.Empty;

    /// <summary>When it was put in service and when it closed, in the order others hear it.</summary>
    private async Task<string> LifeToldAsync(TenantId business) =>
        await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(split_part(subject, '.', 4), ' ' ORDER BY id)
            FROM branches.outbox_messages
            WHERE tenant_id = '{business}' AND subject ~ '^frappe\.branches\.branch\.(launched|closed)\.'
            """
        ) ?? string.Empty;
}
