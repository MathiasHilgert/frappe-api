using System.Net;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>Putting a branch in service, closing it and opening it again, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class LifeTests(BranchesApp app)
{
    private static readonly object Sold = new { reason = "sold" };

    [Test]
    public async Task Branch_IsPutInService_OnceItLacksNothing()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.NewAsync();

        using var early = await client.ActAsync(HttpMethod.Post, branch, "launch");
        var ready = await client.ReadyAsync(branch);
        using var launched = await client.ActAsync(HttpMethod.Post, ready, "launch");
        var read = await ReadAsync(client, branch);
        using var again = await client.ActAsync(HttpMethod.Post, read, "launch");

        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert
            .That(await early.ProblemAsync())
            .Contains("branches.branch.not_ready")
            .And.Contains("address, hours");
        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((read.Text("state"), read.Line("missing"))).IsEqualTo(("inService", string.Empty));
        await Assert.That(await again.ProblemAsync()).Contains("branches.branch.in_service");
        await Assert
            .That(await SubjectsAsync(business))
            .IsEqualTo(
                "frappe.branches.branch.launched.v1 frappe.branches.branch_profile.changed.v1 frappe.branches.schedule.changed.v1"
            );
    }

    /// <summary>
    /// Whatever others hear carries the whole branch, and nothing of where somebody lives nor of how to call them.
    /// </summary>
    [Test]
    public async Task WhatOthersHear_IsWhole_AndHasNothingPersonal()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await WorkingAsync(client);
        using var edited = await client.EditAsync(branch, new { neighbourhood = "Palermo Soho" });
        edited.EnsureSuccessStatusCode();
        using var reached = await client.EditProfileAsync(branch, new { contact = new { phone = "+5491155550009" } });
        reached.EnsureSuccessStatusCode();

        var told = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(payload::text, ' ' ORDER BY id) FROM branches.outbox_messages WHERE tenant_id = '{business}'"
        );

        await Assert
            .That(told)
            .Contains("Palermo Soho")
            .And.Contains("in_service")
            .And.Contains("AR-02000010")
            .And.Contains("es-AR");
        await Assert
            .That(told)
            .DoesNotContain("Honduras")
            .And.DoesNotContain("5491155550009")
            .And.DoesNotContain("-34.58");
    }

    [Test]
    public async Task BranchIsClosed_WithThePassword_AndAReasonToCloseForGood()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await WorkingAsync(client);

        using var unproven = await client.ActAsync(HttpMethod.Post, branch, "closure", Sold);
        using var forAWhile = await proven.ActAsync(HttpMethod.Post, branch, "closure", new { reason = "vacation" });
        using var none = await proven.ActAsync(HttpMethod.Post, branch, "closure", new { reason = (string?)null });
        using var closed = await proven.ActAsync(HttpMethod.Post, branch, "closure", Sold);
        var read = await ReadAsync(client, branch);
        using var again = await proven.ActAsync(HttpMethod.Post, read, "closure", Sold);

        await Assert.That(await unproven.ProblemAsync()).Contains("platform.request.reauthentication_required");
        await Assert
            .That(await forAWhile.ProblemAsync())
            .Contains("branches.reason.unknown")
            .And.Contains("\"field\":\"reason\"");
        await Assert.That(none.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((read.Text("state"), read.Text("closingReason"))).IsEqualTo(("closedForGood", "sold"));
        await Assert.That(read.Line("permissions")).IsEqualTo("branches.branch.close branches.branch.view");
        await Assert.That(await again.ProblemAsync()).Contains("branches.branch.closed_for_good");
        await Assert.That(await SubjectsAsync(business)).Contains("frappe.branches.branch.closed.v1");
    }

    [Test]
    public async Task LastDay_IsSetWithThePassword_AndTakenBackWithoutIt()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await WorkingAsync(client);
        var today = DateOnly.Parse(branch.GetProperty("opening").Text("businessDay"), null);
        var last = new { date = today.AddDays(30), reason = "end_of_lease" };

        using var unproven = await client.ActAsync(HttpMethod.Put, branch, "last-day", last);
        using var passed = await proven.ActAsync(
            HttpMethod.Put,
            branch,
            "last-day",
            last with
            {
                date = today.AddDays(-1),
            }
        );
        using var nothing = await proven.ActAsync(HttpMethod.Put, branch, "last-day", Sold);
        using var set = await proven.ActAsync(HttpMethod.Put, branch, "last-day", last);
        var read = await ReadAsync(client, branch);
        using var back = await client.ActAsync(HttpMethod.Delete, read, "last-day");
        var after = await ReadAsync(client, branch);

        await Assert.That(unproven.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await passed.ProblemAsync()).Contains("branches.last_day.passed");
        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That((set.StatusCode, back.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert.That((read.Text("state"), read.Text("closingReason"))).IsEqualTo(("inService", "end_of_lease"));
        await Assert.That(after.GetProperty("lastDay").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    /// <summary>Nobody had time to write it down yet, and it is closed all the same.</summary>
    [Test]
    public async Task BranchWhoseLastDayPassed_IsClosedForGood_AndThatIsFinal()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var branch = await WorkingAsync(client);
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET last_day = current_date - 3, closing_reason = 'sold' WHERE id = '{branch.Id()}'"
        );

        var read = await ReadAsync(client, branch);
        var listed = (await client.JsonAsync("branches?closed=true")).GetProperty("items")[0];
        using var back = await proven.ActAsync(HttpMethod.Delete, read, "last-day");
        using var edited = await proven.EditAsync(read, new { name = "Otra" });
        using var hours = await proven.PutAsync(read, "hours", BranchSteps.Palermo());
        using var end = await proven.PutAsync(read, "day-end", new { endsAt = "06:00" });
        using var published = await proven.ActAsync(HttpMethod.Post, read, "address-publication");
        using var launched = await proven.ActAsync(HttpMethod.Post, read, "launch");
        using var moved = await proven.ActAsync(
            HttpMethod.Post,
            read,
            "relocation",
            new
            {
                locality = BranchSteps.BuenosAires,
                street = "Gorriti",
                number = "1",
                foundBy = "byHand",
            }
        );

        await Assert.That((read.Text("state"), listed.Text("state"))).IsEqualTo(("closedForGood", "closedForGood"));
        await Assert.That(read.GetProperty("opening").GetProperty("branch").Text("decidedBy")).IsEqualTo("life");
        foreach (var refused in new[] { back, edited, hours, end, published, launched, moved })
            await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.closed_for_good");

        using var reopened = await proven.ActAsync(HttpMethod.Post, read, "reopening", new { });
        using var again = await proven.ActAsync(HttpMethod.Post, await ReadAsync(client, branch), "launch");
        await Assert
            .That((reopened.StatusCode, again.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        await Assert
            .That(
                (await SubjectsAsync(business))
                    .Split(' ')
                    .Count(subject => subject.EndsWith("branch.closed.v1", StringComparison.Ordinal))
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task BranchComesBack_ToPreparation_WithAnotherNameWhenItsOwnWasTaken()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await WorkingAsync(client);
        await app.CloseForGoodAsync(branch.Id());
        await client.NewAsync("Palermo");
        var closed = await ReadAsync(client, branch);

        using var taken = await client.ActAsync(HttpMethod.Post, closed, "reopening", new { });
        using var back = await client.ActAsync(HttpMethod.Post, closed, "reopening", new { name = "Palermo Dos" });
        var read = await ReadAsync(client, branch);
        using var again = await client.ActAsync(HttpMethod.Post, read, "reopening", new { });

        await Assert.That(taken.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await taken.ProblemAsync()).Contains("branches.branch.name_taken");
        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That((read.Text("state"), read.Text("name"), read.Line("missing")))
            .IsEqualTo(("inPreparation", "Palermo Dos", string.Empty));
        await Assert.That(await again.ProblemAsync()).Contains("branches.branch.not_closed");
    }

    /// <summary>The clock of the system counts in smaller pieces than the database keeps.</summary>
    [Test]
    public async Task InstantThatOthersHear_IsTheOneThatIsKept()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        foreach (var name in new[] { "Uno", "Dos", "Tres", "Cuatro" })
            await client.WorkingAsync(name);

        var different = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(told.launched_at, ' ')
            FROM (
                SELECT payload::jsonb ->> 'branchId' AS id, payload::jsonb ->> 'launchedAt' AS launched_at
                FROM branches.outbox_messages
                WHERE tenant_id = '{business}' AND subject = 'frappe.branches.branch.launched.v1'
            ) AS told
            JOIN branches.branches AS kept ON kept.id::text = told.id
            WHERE rpad(substring(told.launched_at FROM '\.(\d+)'), 7, '0') <> to_char(kept.launched_at, 'US') || '0'
            """
        );

        await Assert.That(different).IsNull();
    }

    /// <summary>One place is left, and five want it: two that come back and three that are new.</summary>
    [Test]
    public async Task ReopeningAndCreatingAtOnce_NeverPassTheMaximum()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        List<JsonElement> closed = [];
        foreach (var name in new[] { "Uno", "Dos" })
        {
            var branch = await client.NewAsync(name);
            await app.CloseForGoodAsync(branch.Id());
            closed.Add(await ReadAsync(client, branch));
        }

        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.branches (id, tenant_id, name, folded_name, type, offers, country, locality_code, currency,  is_address_public, created_at, created_by, modified_at, modified_by, version)
            SELECT gen_random_uuid(), tenant_id, 'Llena ' || n, 'llena ' || n, type, offers, country, locality_code, currency,  is_address_public, created_at, created_by, modified_at, modified_by, 1
            FROM branches.branches, generate_series(1, 49) AS n WHERE id = '{closed[0].Id()}';
            {BranchSteps.ProfilesOfTheRest}
            """
        );

        var answers = await Task.WhenAll([
            .. closed.Select(one => client.ActAsync(HttpMethod.Post, one, "reopening", new { })),
            .. Enumerable.Range(1, 3).Select(n => client.CreateAsync($"Nueva {n}")),
        ]);
        var done = answers.Count(answer => answer.IsSuccessStatusCode);
        foreach (var answer in answers)
            answer.Dispose();

        await Assert.That(done).IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.branches WHERE tenant_id = '{business}' AND closed_for_good_at IS NULL"
                )
            )
            .IsEqualTo(50);
    }

    /// <summary>One of them wins: either it works and keeps its hours, or it lost them and was not ready.</summary>
    [Test]
    public async Task LaunchWhileItsHoursAreTakenAway_NeverLeavesItWorkingWithNone()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var closed = BranchSteps.Palermo();
        closed["services"] = null;
        foreach (var day in BranchSteps.Days)
            closed["week"]![day] = new System.Text.Json.Nodes.JsonObject { ["kind"] = "closed" };

        for (var round = 0; round < 12; round++)
        {
            var branch = await client.ReadyAsync(await client.NewAsync($"Ronda {round}"));
            var answers = await Task.WhenAll(
                client.ActAsync(HttpMethod.Post, branch, "launch"),
                client.PutAsync(branch, "hours", closed)
            );
            foreach (var answer in answers)
                answer.Dispose();

            var read = await ReadAsync(client, branch);
            await Assert.That(read.Text("state") is "inService" && read.Line("missing").Length > 0).IsFalse();
        }
    }

    [Test]
    [Arguments("", 403, 403, 403)]
    [Arguments("branches.branch.create", 204, 403, 403)]
    [Arguments("branches.branch.close", 403, 204, 204)]
    [Arguments("branches.branch.edit", 403, 403, 403)]
    public async Task EachAct_AsksForItsPermission(string permission, int launch, int back, int reopen)
    {
        var business = await app.NewTenantAsync();
        using var owner = app.Owner(business);
        var ready = await owner.ReadyAsync(await owner.NewAsync("Lista"));
        var working = await WorkingAsync(owner, "Abierta");
        var closed = await owner.NewAsync("Cerrada");
        await app.CloseForGoodAsync(closed.Id());
        using var client = app.HttpFor(business, permission.Length == 0 ? [] : [permission]);

        using var launching = await client.ActAsync(HttpMethod.Post, ready, "launch");
        using var takingBack = await client.ActAsync(HttpMethod.Delete, working, "last-day");
        using var reopening = await client.ActAsync(HttpMethod.Post, closed, "reopening", new { });

        await Assert
            .That(((int)launching.StatusCode, (int)takingBack.StatusCode, (int)reopening.StatusCode))
            .IsEqualTo((launch, back, reopen));
    }

    [Test]
    public async Task LifeOfTheBranchOfAnotherBusiness_IsNotFound()
    {
        using var owner = app.Owner(await app.NewTenantAsync());
        var branch = await owner.NewAsync();
        using var other = app.ProvenOwner(await app.NewTenantAsync());

        using var launch = await other.ActAsync(HttpMethod.Post, branch, "launch");
        using var close = await other.ActAsync(HttpMethod.Post, branch, "closure", Sold);
        using var set = await other.ActAsync(
            HttpMethod.Put,
            branch,
            "last-day",
            new { date = "2027-06-01", reason = "sold" }
        );
        using var back = await other.ActAsync(HttpMethod.Delete, branch, "last-day");
        using var reopen = await other.ActAsync(HttpMethod.Post, branch, "reopening", new { });

        foreach (var answer in new[] { launch, close, set, back, reopen })
            await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static Task<JsonElement> ReadAsync(HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");

    private static async Task<JsonElement> WorkingAsync(HttpClient client, string name = "Palermo")
    {
        var ready = await client.ReadyAsync(await client.NewAsync(name));
        using var launched = await client.ActAsync(HttpMethod.Post, ready, "launch");
        launched.EnsureSuccessStatusCode();
        return await ReadAsync(client, ready);
    }

    private async Task<string> SubjectsAsync(TenantId business) =>
        await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(subject, ' ' ORDER BY subject) FROM branches.outbox_messages
            WHERE tenant_id = '{business}' AND {BranchSteps.NoJob}
            """
        ) ?? string.Empty;
}
