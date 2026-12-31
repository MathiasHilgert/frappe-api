using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>Days in a row, next hours, and the same for several branches, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class PeriodTests(BranchesApp app)
{
    [Test]
    public async Task Period_IsReadAsItWasSent_AndIsTakenAway()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var today = branch.Today();
        var id = Guid.CreateVersion7();
        var body = new
        {
            firstDay = Text(today.AddDays(5)),
            lastDay = Text(today.AddDays(9)),
            reason = "vacation",
        };

        using var set = await client.PutAsync(branch, $"periods/{id}", body);
        var read = await ReadAsync(client, branch);
        var opening = (await client.JsonAsync($"branches/{branch.Id()}/opening?at={Text(today.AddDays(7))}T10:00"))
            .GetProperty("opening")
            .GetProperty("branch");
        using var overlapping = await client.PutAsync(
            read,
            $"periods/{Guid.CreateVersion7()}",
            new { firstDay = Text(today.AddDays(9)) }
        );
        using var cleared = await client.ClearAsync(read, $"periods/{id}");
        var after = await ReadAsync(client, branch);

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(read.GetProperty("schedule").GetProperty("periods")[0].GetRawText())
            .IsEqualTo(
                $$"""{"id":"{{id}}","firstDay":"{{body.firstDay}}","lastDay":"{{body.lastDay}}","hours":null,"reason":"vacation"}"""
            );
        await Assert.That((opening.Text("decidedBy"), opening.Text("reason"))).IsEqualTo(("period", "vacation"));
        await Assert.That(overlapping.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await overlapping.ProblemAsync()).Contains("branches.schedule.period_overlaps");
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.GetProperty("schedule").GetProperty("periods").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task PeriodThatCannotBe_IsRefused()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var today = branch.Today();
        var hours = BranchSteps.Palermo();

        await AssertRefusedAsync(new { }, "platform.request");
        await AssertRefusedAsync(
            new { firstDay = Text(today), lastDay = Text(today.AddDays(-1)) },
            "period_ends_before_it_starts"
        );
        await AssertRefusedAsync(new { firstDay = Text(today.AddDays(-1)) }, "branches.schedule.period_passed");
        await AssertRefusedAsync(new { firstDay = Text(today), hours }, "period_needs_an_end");
        await AssertRefusedAsync(
            new
            {
                firstDay = Text(today),
                lastDay = Text(today),
                hours,
                reason = "vacation",
            },
            "branches.reason.not_expected"
        );
        await AssertRefusedAsync(new { firstDay = Text(today), reason = "sold" }, "branches.reason.unknown");
        hours.Remove("services");
        await AssertRefusedAsync(
            new
            {
                firstDay = Text(today),
                lastDay = Text(today),
                hours,
            },
            "services_missing"
        );

        async Task AssertRefusedAsync(object body, string says)
        {
            using var refused = await client.PutAsync(branch, $"periods/{Guid.CreateVersion7()}", body);
            await Assert.That((int)refused.StatusCode).IsBetween(400, 422);
            await Assert.That(await refused.ProblemAsync()).Contains(says);
        }
    }

    [Test]
    public async Task NextHours_AreLoadedToday_AndCountFromTheirDay()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var from = branch.Today().AddDays(20);
        var hours = BranchSteps.Palermo();
        foreach (var day in BranchSteps.Days)
            hours["week"]![day] = new JsonObject { ["kind"] = "allDay" };

        using var set = await client.PutAsync(branch, "next-hours", new { from = Text(from), hours });
        var read = await ReadAsync(client, branch);
        var before = await IsOpenAsync(from.AddDays(-1));
        var after = await IsOpenAsync(from);
        using var early = await client.PutAsync(read, "next-hours", new { from = Text(branch.Today()), hours });
        using var cleared = await client.ClearAsync(read, "next-hours");

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(read.GetProperty("schedule").GetProperty("nextHours").Text("from")).IsEqualTo(Text(from));
        await Assert.That((before, after)).IsEqualTo((false, true));
        await Assert.That(await early.ProblemAsync()).Contains("branches.schedule.next_hours_not_ahead");
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That((await ReadAsync(client, branch)).GetProperty("schedule").GetProperty("nextHours").ValueKind)
            .IsEqualTo(JsonValueKind.Null);

        async Task<bool> IsOpenAsync(DateOnly day) =>
            (await client.JsonAsync($"branches/{branch.Id()}/opening?at={Text(day)}T16:00"))
                .GetProperty("opening")
                .GetProperty("branch")
                .GetProperty("isOpen")
                .GetBoolean();
    }

    /// <summary>One had something, one is of nobody here, one cannot: the others have it all the same.</summary>
    [Test]
    public async Task DateOfAGroup_IsLoadedWhereItCanBe_AndTellsWhatHappenedInEach()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        using var stranger = app.Owner(await app.NewTenantAsync());
        var free = await client.WorkingAsync("Libre");
        var busy = await client.WorkingAsync("Ocupada");
        var closed = await client.NewAsync("Cerrada");
        await app.CloseForGoodAsync(closed.Id());
        var foreign = await stranger.NewAsync();
        var day = Text(free.Today().AddDays(4));
        using var before = await client.PutAsync(
            busy,
            $"special-dates/{day}",
            new { hours = new { kind = "closed" }, reason = "works" }
        );
        before.EnsureSuccessStatusCode();
        Guid[] branchIds = [free.Id(), busy.Id(), closed.Id(), foreign.Id(), free.Id()];
        var key = Guid.CreateVersion7().ToString();
        object body = new
        {
            branchIds,
            date = day,
            hours = new { kind = "closed" },
            reason = "vacation",
        };

        using var loaded = await client.LoadAsync("branch-special-dates", body, key);
        using var again = await client.LoadAsync("branch-special-dates", body, key);

        var told = await loaded.JsonAsync();
        await Assert.That(loaded.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(Outcomes(told))
            .IsEqualTo("loaded alreadyHasOne refused:branches.branch.closed_for_good notFound");
        await Assert
            .That(told.GetProperty("results")[2].Text("title"))
            .IsEqualTo("La sucursal está cerrada definitivamente");
        await Assert.That((await again.JsonAsync()).GetRawText()).IsEqualTo(told.GetRawText());
        await Assert
            .That((await ReadAsync(client, free)).GetProperty("schedule").GetProperty("specialDates")[0].Text("reason"))
            .IsEqualTo("vacation");
        await Assert
            .That((await ReadAsync(client, busy)).GetProperty("schedule").GetProperty("specialDates")[0].Text("reason"))
            .IsEqualTo("works");
        await Assert
            .That(
                (await stranger.JsonAsync($"branches/{foreign.Id()}"))
                    .GetProperty("schedule")
                    .GetProperty("specialDates")
                    .GetArrayLength()
            )
            .IsEqualTo(0);
    }

    /// <summary>Each branch keeps its own, and what others hear of each is what it has.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task WhatIsLoadedForSeveral_IsKeptByEachOne(bool replaces)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        List<JsonElement> branches = [];
        foreach (var name in new[] { "Uno", "Dos", "Tres" })
            branches.Add(await client.WorkingAsync(name));

        var (day, first, last) = (
            branches[0].Today().AddDays(4),
            branches[0].Today().AddDays(10),
            branches[0].Today().AddDays(12)
        );
        Guid[] branchIds = [.. branches.Select(branch => branch.Id())];
        if (replaces)
            await FillAsync(client, branchIds, day);

        using var date = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds,
                date = Text(day),
                hours = new { kind = "closed" },
                replaces,
            }
        );
        using var period = await client.LoadAsync(
            "branch-periods",
            new
            {
                branchIds,
                firstDay = Text(first),
                lastDay = Text(last),
                replaces,
            }
        );

        await Assert.That(Outcomes(await date.JsonAsync())).IsEqualTo("loaded loaded loaded");
        await Assert.That(Outcomes(await period.JsonAsync())).IsEqualTo("loaded loaded loaded");
        foreach (var branch in branches)
        {
            var schedule = (await ReadAsync(client, branch)).GetProperty("schedule");
            var dates = schedule.GetProperty("specialDates").EnumerateArray().ToList();
            await Assert.That(dates.Single().GetProperty("hours").Text("kind")).IsEqualTo("closed");
            await Assert.That(schedule.GetProperty("periods").GetArrayLength()).IsEqualTo(1);
            var told = await app.ScalarAsOwnerAsync<long>(
                $"SELECT max(aggregate_version) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject = 'frappe.branches.schedule.changed.v1' AND aggregate_id = '{branch.Id()}'"
            );
            await Assert.That(told).IsEqualTo(schedule.GetProperty("version").GetInt64());
        }
    }

    [Test]
    public async Task DateOfAGroup_TakesThePlaceOfWhatThereWas_WhenItReplaces()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var day = Text(branch.Today().AddDays(4));
        using var before = await client.PutAsync(
            branch,
            $"special-dates/{day}",
            new { hours = new { kind = "closed" }, reason = "works" }
        );
        before.EnsureSuccessStatusCode();
        Guid[] branchIds = [branch.Id()];

        using var replaced = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds,
                date = day,
                hours = new { kind = "closed" },
                replaces = true,
            }
        );

        await Assert.That(Outcomes(await replaced.JsonAsync())).IsEqualTo("loaded");
        await Assert
            .That(
                (await ReadAsync(client, branch))
                    .GetProperty("schedule")
                    .GetProperty("specialDates")[0]
                    .GetProperty("reason")
                    .ValueKind
            )
            .IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task PeriodOfAGroup_IsOfEachBranch_WithAnIdOfItsOwn()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var (one, two) = (await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        var first = one.Today().AddDays(3);
        using var before = await client.PutAsync(
            two,
            $"periods/{Guid.CreateVersion7()}",
            new { firstDay = Text(first.AddDays(-1)), lastDay = Text(first.AddDays(1)) }
        );
        before.EnsureSuccessStatusCode();
        Guid[] branchIds = [one.Id(), two.Id()];

        using var left = await client.LoadAsync(
            "branch-periods",
            new
            {
                branchIds,
                firstDay = Text(first),
                lastDay = Text(first.AddDays(5)),
            }
        );
        using var replaced = await client.LoadAsync(
            "branch-periods",
            new
            {
                branchIds = new[] { two.Id() },
                firstDay = Text(first),
                lastDay = Text(first.AddDays(5)),
                replaces = true,
            }
        );

        await Assert.That(Outcomes(await left.JsonAsync())).IsEqualTo("loaded alreadyHasOne");
        await Assert.That(Outcomes(await replaced.JsonAsync())).IsEqualTo("loaded");
        var (ofOne, ofTwo) = (await PeriodsAsync(one), await PeriodsAsync(two));
        await Assert.That((ofOne.Count, ofTwo.Count)).IsEqualTo((1, 2));
        await Assert.That(ofOne[0].Id()).IsNotEqualTo(ofTwo[1].Id());
        await Assert.That(ofTwo[0].Text("lastDay")).IsEqualTo(Text(first.AddDays(-1)));

        async Task<List<JsonElement>> PeriodsAsync(JsonElement branch) =>
            [.. (await ReadAsync(client, branch)).GetProperty("schedule").GetProperty("periods").EnumerateArray()];
    }

    [Test]
    public async Task Group_IsOfSomeBranches_AndFiftyAtMost()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var many = Enumerable.Range(0, 51).Select(_ => Guid.CreateVersion7()).ToArray();

        using var none = await client.LoadAsync(
            "branch-periods",
            new { branchIds = Array.Empty<Guid>(), firstDay = "2027-06-01" }
        );
        using var tooMany = await client.LoadAsync("branch-periods", new { branchIds = many, firstDay = "2027-06-01" });
        using HttpRequestMessage unnamed = new(HttpMethod.Post, BranchSteps.At("branch-periods"));
        using var noKey = await client.SendAsync(unnamed);

        await Assert.That(await none.ProblemAsync()).Contains("branches.group.empty");
        await Assert.That(await tooMany.ProblemAsync()).Contains("branches.group.too_many");
        await Assert.That(noKey.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    /// <summary>They hold the same branches in the same order, so neither waits for the other for ever.</summary>
    [Test]
    public async Task GroupsAtOnce_NeverBlockEachOther()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        List<Guid> branches = [];
        foreach (var name in new[] { "Uno", "Dos", "Tres", "Cuatro" })
            branches.Add((await client.NewAsync(name)).Id());

        var today = (await client.JsonAsync($"branches/{branches[0]}")).Today();
        var answers = await Task.WhenAll(
            Enumerable
                .Range(1, 12)
                .Select(day =>
                    client.LoadAsync(
                        "branch-special-dates",
                        new
                        {
                            branchIds = day % 2 == 0 ? branches : Enumerable.Reverse(branches),
                            date = Text(today.AddDays(day)),
                            hours = new { kind = "closed" },
                        }
                    )
                )
        );

        foreach (var answer in answers)
        {
            await Assert.That(Outcomes(await answer.JsonAsync())).IsEqualTo("loaded loaded loaded loaded");
            answer.Dispose();
        }
    }

    [Test]
    public async Task ScheduleOfAnotherBusiness_IsNotFound_AndAsksForItsPermission()
    {
        var business = await app.NewTenantAsync();
        using var owner = app.Owner(business);
        var branch = await owner.NewAsync();
        using var other = app.Owner(await app.NewTenantAsync());
        using var viewer = app.HttpFor(business, "branches.branch.view", "branches.schedule.pause");
        var period = new { firstDay = Text(branch.Today()) };
        var next = new { from = Text(branch.Today().AddDays(1)), hours = BranchSteps.Palermo() };

        foreach (var (client, status) in new[] { (other, HttpStatusCode.NotFound), (viewer, HttpStatusCode.Forbidden) })
        {
            using var set = await client.PutAsync(branch, $"periods/{Guid.CreateVersion7()}", period);
            using var clear = await client.ClearAsync(branch, $"periods/{Guid.CreateVersion7()}");
            using var plan = await client.PutAsync(branch, "next-hours", next);
            using var unplan = await client.ClearAsync(branch, "next-hours");
            foreach (var answer in new[] { set, clear, plan, unplan })
                await Assert.That(answer.StatusCode).IsEqualTo(status);
        }

        using var group = await viewer.LoadAsync(
            "branch-periods",
            new { branchIds = new[] { branch.Id() }, period.firstDay }
        );
        await Assert.That(group.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Task<JsonElement> ReadAsync(HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");

    private static string Outcomes(JsonElement group) =>
        string.Join(
            ' ',
            group
                .GetProperty("results")
                .EnumerateArray()
                .Select(one => one.Text("outcome") is "refused" ? $"refused:{one.Text("code")}" : one.Text("outcome"))
        );

    /// <summary>All of them have something loaded that day.</summary>
    private static async Task FillAsync(HttpClient client, Guid[] branchIds, DateOnly day)
    {
        using var loaded = await client.LoadAsync(
            "branch-special-dates",
            new
            {
                branchIds,
                date = Text(day),
                hours = BranchSteps.Day("10:00-11:00"),
                services = new { delivery = new { kind = "closed" } },
            }
        );
        loaded.EnsureSuccessStatusCode();
    }
}
