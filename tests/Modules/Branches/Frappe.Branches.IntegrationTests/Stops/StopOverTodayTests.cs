using System.Net;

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
                hours = BranchSteps.Palermo(),
                confirms = true,
                expectedScheduleVersion = read.GetProperty("schedule").GetProperty("version").GetInt64(),
            }
        );

        await Assert
            .That(converted.StatusCode)
            .IsEqualTo(HttpStatusCode.NoContent)
            .Because(await converted.ProblemAsync());
    }
}
