using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frappe.Branches.IntegrationTests.Schedules;

/// <summary>A branch whose normal week changes on a day to come, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class NextHoursTests(BranchesApp app)
{
    private static readonly object Delivery = new { offers = new[] { "delivery" } };
    private static readonly object Pickup = new { offers = new[] { "pickup" } };

    /// <summary>It opened on no day until yesterday, when its next hours began.</summary>
    [Test]
    public async Task BranchWhoseNextHoursBegan_IsLaunched()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.ReadyAsync(await client.NewAsync());
        using var closed = await client.PutAsync(branch, "hours", Every(new() { ["kind"] = "closed" }));
        closed.EnsureSuccessStatusCode();
        branch = await PlanAsync(client, branch, Every(new() { ["kind"] = "allDay" }));
        await BeginNextHoursAsync(branch);
        branch = await client.JsonAsync($"branches/{branch.Id()}");

        using var launched = await client.ActAsync(HttpMethod.Post, branch, "launch");

        await Assert
            .That(launched.StatusCode)
            .IsEqualTo(HttpStatusCode.NoContent)
            .Because($"it lacks '{branch.Line("missing")}', and says {await launched.ProblemAsync()}");
    }

    /// <summary>The week of before was of delivery only. The one that began yesterday opens for everything.</summary>
    [Test]
    public async Task BranchWhoseNextHoursBegan_MayOfferWhatTheyOpenFor()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var delivery = Every(new() { ["kind"] = "closed" });
        delivery["services"] = new JsonObject
        {
            ["delivery"] = new JsonObject { ["week"] = Every(new() { ["kind"] = "allDay" })["week"]!.DeepClone() },
        };
        var branch = await client.WorkingAsync();
        using var offered = await client.EditAsync(branch, Delivery);
        offered.EnsureSuccessStatusCode();
        using var hours = await client.PutAsync(branch, "hours", delivery);
        hours.EnsureSuccessStatusCode();
        branch = await client.JsonAsync($"branches/{branch.Id()}");
        branch = await PlanAsync(client, branch, Every(new() { ["kind"] = "allDay" }));
        await BeginNextHoursAsync(branch);

        using var edited = await client.EditAsync(branch, Pickup);

        await Assert.That(edited.IsSuccessStatusCode).IsTrue().Because(await edited.ProblemAsync());
    }

    [Test]
    public async Task BranchLaunchedWithOnlyNextHours_IsNotLeftWithNone()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        using var address = await client.ActAsync(
            HttpMethod.Put,
            branch,
            "address",
            new
            {
                locality = BranchSteps.BuenosAires,
                street = "Honduras",
                number = "5500",
                foundBy = "byHand",
            }
        );
        address.EnsureSuccessStatusCode();
        branch = await PlanAsync(client, branch, BranchSteps.Palermo());
        using var launched = await client.ActAsync(HttpMethod.Post, branch, "launch");
        launched.EnsureSuccessStatusCode();
        branch = await client.JsonAsync($"branches/{branch.Id()}");

        using var cleared = await client.ClearAsync(branch, "next-hours");

        var after = await client.JsonAsync($"branches/{branch.Id()}");
        await Assert
            .That($"{after.Text("state")} {after.Line("missing")}")
            .IsEqualTo("inService ")
            .Because($"taking them away answered {(int)cleared.StatusCode}");
    }

    private static async Task<JsonElement> PlanAsync(HttpClient client, JsonElement branch, JsonObject hours)
    {
        var read = await client.JsonAsync($"branches/{branch.Id()}");
        var from = read.Today().AddDays(20).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using var planned = await client.PutAsync(read, "next-hours", new { from, hours });
        planned.EnsureSuccessStatusCode();
        return await client.JsonAsync($"branches/{branch.Id()}");
    }

    /// <summary>The same week, every day.</summary>
    private static JsonObject Every(JsonObject day)
    {
        JsonObject week = [];
        foreach (var name in BranchSteps.Days)
            week[name] = day.DeepClone();

        return new()
        {
            ["week"] = week,
            ["lastOrderMinutes"] = 0,
            ["services"] = new JsonObject(),
        };
    }

    /// <summary>What time does: their day was yesterday, and nobody touched anything since.</summary>
    private Task BeginNextHoursAsync(JsonElement branch) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE branches.schedules SET next_week_from = current_date - 1 WHERE id = '{branch.Id()}'"
        );
}
