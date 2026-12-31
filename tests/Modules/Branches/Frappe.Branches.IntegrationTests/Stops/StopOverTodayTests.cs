using System.Net;
using System.Text.Json;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>
/// A food truck that was at a weekly stop today, for the first time, and stays somewhere the same day.
/// </summary>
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

    /// <summary>
    /// It is there all day, and is said to go somewhere else at five, which passed: what is written of tonight is
    /// hidden with the rest, two requests later. For two minutes after five nothing passed yet, so it waits for them.
    /// </summary>
    [Test]
    public async Task PlaceOfTonight_IsHidden_AfterItsStreetWasCorrected()
    {
        await FrappeApp.WaitUntilAsync(
            () => Task.FromResult(TimeProvider.System.GetUtcNow() is not { Hour: 8, Minute: < 2 }),
            "two past five in Buenos Aires",
            TimeSpan.FromMinutes(3)
        );
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var stop = await client.StopAsync(truck, StopSteps.Weekly(truck.Today(), from: "05:02", to: "04:59"));
        var said = JsonSerializer.SerializeToNode(StopSteps.Weekly(truck.Today(), from: "05:00", to: "05:01"))!;
        said["place"]!["street"] = "Serrano 1502";
        using var moved = await client.PutAsync(await client.AgainAsync(truck), $"stops/{stop.Id()}", said);
        moved.EnsureSuccessStatusCode();
        var before = (await client.AgainAsync(truck)).StopsOf();

        using var hidden = await client.DeleteAsync(
            BranchSteps.At($"branches/{truck.Id()}/stops/{stop.Id()}/publication")
        );
        hidden.EnsureSuccessStatusCode();

        var after = (await client.AgainAsync(truck)).StopsOf();
        await Assert.That((before.Length, after.Length)).IsEqualTo((2, 2));
        await Assert.That(before.All(one => one.GetProperty("isPublic").GetBoolean())).IsTrue();
        await Assert.That(after.Any(one => one.GetProperty("isPublic").GetBoolean())).IsFalse();
    }
}
