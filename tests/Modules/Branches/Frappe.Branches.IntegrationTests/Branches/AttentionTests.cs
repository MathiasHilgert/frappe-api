using System.Text.Json;
using Frappe.Branches.Application.Branches.SettleBranches;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>What other modules hear that a branch needs, so they tell its owners.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class AttentionTests(BranchesApp app)
{
    private static readonly DateTimeOffset Now = TimeProvider.System.GetUtcNow();

    [Test]
    public async Task EachNeed_IsToldOfItsBranch_AndOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.WorkingAsync("Bien");
        var closed = await client.WorkingAsync("Cerrada sin fecha");
        var old = await client.NewAsync("Olvidada");
        await client.NewAsync("Nueva");
        using var closure = await client.PutAsync(
            closed,
            $"periods/{Guid.CreateVersion7()}",
            new { firstDay = closed.Today() }
        );
        closure.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.periods SET first_day = first_day - 40 WHERE schedule_id = '{closed.Id()}';
            UPDATE branches.branches SET created_at = created_at - interval '31 days' WHERE id = '{old.Id()}';
            """
        );

        await SettleAsync(business, Now);
        await SettleAsync(business, Now.AddHours(1));
        var first = await ToldAsync(business);
        await SettleAsync(business, Now.AddDays(31));

        await Assert
            .That(first)
            .IsEquivalentTo([$"closed_without_end {closed.Id()}", $"long_in_preparation {old.Id()}"]);
        await Assert
            .That(
                (await ToldAsync(business)).Count(told =>
                    told.StartsWith("closed_without_end", StringComparison.Ordinal)
                )
            )
            .IsEqualTo(2);
    }

    [Test]
    public async Task FoodTruckWhoseLastStopEnded_IsTold_AndAgainTheNextTime()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var truck = await client.NewAsync("Camión", "food_truck");
        using var added = await client.PostAsync(truck, "stops", Stop(truck.Today().AddDays(2)));
        added.EnsureSuccessStatusCode();
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();

        await SettleAsync(business, Now);
        var before = await ToldAsync(business);
        await SettleAsync(business, Now.AddDays(4));
        await SettleAsync(business, Now.AddDays(5));
        using var another = await client.PostAsync(truck, "stops", Stop(truck.Today().AddDays(10)));
        another.EnsureSuccessStatusCode();
        await SettleAsync(business, Now.AddDays(6));
        await SettleAsync(business, Now.AddDays(12));

        await Assert.That(before).IsEmpty();
        await Assert
            .That(await ToldAsync(business))
            .IsEquivalentTo([$"no_stops_ahead {truck.Id()}", $"no_stops_ahead {truck.Id()}"]);
    }

    /// <summary>Its business took away the telephone it inherited. Nobody waits for the next hour to know.</summary>
    [Test]
    public async Task BranchLeftWithNoContact_IsToldAtOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var inherits = await client.WorkingAsync("Hereda");
        var own = await client.WorkingAsync("Propio");
        using var edited = await client.EditProfileAsync(own, new { contact = new { phone = "+5491155550009" } });
        edited.EnsureSuccessStatusCode();
        app.Businesses.Say(
            business,
            KnownBusinesses.Usual with
            {
                Contact = new(null, null, null, null, null, null, null, null),
            }
        );

        await app.PublishProfileChangedAsync(business);
        await FrappeApp.WaitUntilAsync(async () => (await ToldAsync(business)).Count > 0, "somebody is told");
        await SettleAsync(business, Now.AddHours(2));

        await Assert.That(await ToldAsync(business)).IsEquivalentTo([$"no_contact {inherits.Id()}"]);
        await Assert.That((await client.JsonAsync($"branches/{inherits.Id()}")).Line("missing")).IsEqualTo("contact");
    }

    /// <summary>It was put right and it happened again, with nothing else that needs anybody in between.</summary>
    [Test]
    public async Task ContactThatIsTakenAwayTwice_IsToldTwice()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        await client.WorkingAsync();
        var none = KnownBusinesses.Usual with { Contact = new(null, null, null, null, null, null, null, null) };

        foreach (var facts in new[] { none, KnownBusinesses.Usual, none })
        {
            app.Businesses.Say(business, facts);
            await SettleAsync(business, Now);
        }

        await Assert.That(await ToldAsync(business)).Count().IsEqualTo(2);
    }

    /// <summary>Nothing is asked of a business that does not work.</summary>
    [Test]
    public async Task BusinessThatIsStopped_IsToldNothing()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var old = await client.NewAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET created_at = created_at - interval '31 days' WHERE id = '{old.Id()}'"
        );
        app.Businesses.Say(business, KnownBusinesses.Usual with { IsActive = false });

        await SettleAsync(business, Now);
        var stopped = await ToldAsync(business);
        app.Businesses.Say(business, KnownBusinesses.Usual);
        await SettleAsync(business, Now);

        await Assert.That(stopped).IsEmpty();
        await Assert.That(await ToldAsync(business)).Count().IsEqualTo(1);
    }

    /// <summary>It is told, and it is no change of the branch: whoever is editing it is not stopped.</summary>
    [Test]
    public async Task WhatIsTold_LeavesTheVersionOfTheBranch()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var old = await client.NewAsync();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET created_at = created_at - interval '31 days' WHERE id = '{old.Id()}'"
        );

        await SettleAsync(business, Now);
        using var edited = await client.EditAsync(old, new { name = "Otra" });

        await Assert.That(await ToldAsync(business)).Count().IsEqualTo(1);
        await Assert.That(edited.IsSuccessStatusCode).IsTrue();
    }

    private static object Stop(DateOnly day) =>
        new
        {
            date = $"{day:yyyy-MM-dd}",
            hours = new { from = "12:00", to = "15:00" },
            isPublic = true,
            place = new { name = "Plaza", locality = BranchSteps.BuenosAires },
        };

    private async Task SettleAsync(TenantId business, DateTimeOffset at)
    {
        var settled = await app.SystemFor(business).SendAsync<SettleBranches, Result>(new(at));
        await Assert.That(settled.Value!.IsFailure ? settled.Value.Error.Code : null).IsNull();
    }

    private async Task<IReadOnlyList<string>> ToldAsync(TenantId business)
    {
        var told = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT coalesce(json_agg(payload::json ORDER BY id), '[]')::text FROM branches.outbox_messages
            WHERE tenant_id = '{business}' AND subject = 'frappe.branches.branch.attention_needed.v1'
            """
        );
        return
        [
            .. JsonSerializer
                .Deserialize<JsonElement>(told!)
                .EnumerateArray()
                .Select(one => $"{one.Text("what")} {one.GetProperty("branchId").GetGuid()}"),
        ];
    }
}
