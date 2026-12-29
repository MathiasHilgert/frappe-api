using System.Net;
using System.Text.Json;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>A food truck that was at a weekly stop today, for the first time, and stays somewhere the same day.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class StopOverTodayTests(BranchesApp app)
{
    /// <summary>The day of work begins at five, so the first minute of it is over at any hour but that one.</summary>
    [Test]
    public async Task WeeklyStopThatBeganToday_AndIsOver_LetsItsTruckStaySomewhere()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        await client.StopAsync(truck, StopSteps.Weekly(truck.Today(), from: "05:00", to: "05:01"));
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(3)));
        using var launched = await client.ActAsync(HttpMethod.Post, await client.AgainAsync(truck), "launch");
        launched.EnsureSuccessStatusCode();
        var read = await client.AgainAsync(truck);

        using var converted = await client.ActAsync(
            HttpMethod.Post,
            read,
            "conversion",
            new
            {
                type = "dining_room",
                address = new
                {
                    locality = BranchSteps.BuenosAires,
                    street = "Honduras",
                    number = "5500",
                    foundBy = "byHand",
                },
                hours = new
                {
                    week = BranchSteps.Days.ToDictionary(
                        day => day,
                        _ => new { kind = "allDay" },
                        StringComparer.Ordinal
                    ),
                },
                confirms = true,
                expectedScheduleVersion = read.GetProperty("schedule").GetProperty("version").GetInt64(),
            }
        );

        await Assert
            .That(converted.StatusCode)
            .IsEqualTo(HttpStatusCode.NoContent)
            .Because(await converted.ProblemAsync());

        // The stop stays written, and it is not at it any more nor goes there.
        var after = await client.AgainAsync(truck);
        await Assert.That(after.StopsOf()).IsEmpty();
        await Assert.That(after.GetProperty("opening").GetProperty("stopId").ValueKind).IsEqualTo(JsonValueKind.Null);
    }
}
