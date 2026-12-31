using System.Net;
using System.Text.Json;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>A branch that becomes a food truck, or stops being one, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class ConversionTests(BranchesApp app)
{
    private static object Honduras { get; } = new
    {
        locality = BranchSteps.BuenosAires,
        street = "Honduras",
        number = "5500",
        foundBy = "byHand",
    };

    [Test]
    public async Task BranchInService_BecomesAFoodTruck_AndIsTheSameBranch()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var day = branch.Today().AddDays(3);

        using var edited = await client.EditAsync(branch, new { type = "food_truck" });
        using var converted = await ConvertAsync(
            client,
            branch,
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(day),
                confirms = true,
            }
        );
        var truck = await client.AgainAsync(branch);

        await Assert.That(await edited.ProblemAsync()).Contains("branches.type.needs_conversion");
        await Assert.That(converted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((truck.Text("type"), truck.Text("state"))).IsEqualTo(("food_truck", "inService"));
        await Assert.That(truck.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(truck.GetProperty("schedule").GetProperty("hours").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(truck.StopsOf().Single().Text("date")).IsEqualTo(day.Text());
        await Assert.That(truck.Line("missing")).IsEqualTo(string.Empty);
    }

    /// <summary>
    /// Its address, its hours and what it had loaded with hours of its own do not come back, so somebody confirms it.
    /// </summary>
    [Test]
    public async Task BranchWithAPlace_IsToldWhatItLoses_BeforeItGoesOnTheRoad()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var empty = await client.NewAsync("Vacía");
        var day = branch.Today().AddDays(3);
        using var dated = await client.PutAsync(
            branch,
            $"special-dates/{day.Text()}",
            new { hours = BranchSteps.Day("10:00-11:00"), services = new { delivery = new { kind = "closed" } } }
        );
        dated.EnsureSuccessStatusCode();
        using var next = await client.PutAsync(
            await client.AgainAsync(branch),
            "next-hours",
            new { from = day.AddDays(10).Text(), hours = BranchSteps.Palermo() }
        );
        next.EnsureSuccessStatusCode();
        branch = await client.AgainAsync(branch);
        var stop = StopSteps.Once(day);

        using var asked = await ConvertAsync(client, branch, new { type = "food_truck", stop });
        var after = await client.AgainAsync(branch);
        using var confirmed = await ConvertAsync(
            client,
            branch,
            new
            {
                type = "food_truck",
                stop,
                confirms = true,
            }
        );
        using var nothing = await ConvertAsync(client, empty, new { type = "food_truck", stop });

        await Assert
            .That(await asked.ProblemAsync())
            .Contains("branches.branch.place_is_lost")
            .And.Contains("its address, its hours, its next hours, 1 special date");
        await Assert.That(after.GetRawText()).IsEqualTo(branch.GetRawText());
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// Once their day came they are its hours, though nobody touched them, and nothing else is ahead.
    /// </summary>
    [Test]
    public async Task NextHoursThatBegan_AreNotToldAsMoreThatIsLost()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var day = branch.Today().AddDays(3);
        using var next = await client.PutAsync(
            branch,
            "next-hours",
            new { from = day.Text(), hours = BranchSteps.Palermo() }
        );
        next.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.schedules SET next_week_from = '{branch.Today().AddDays(-1).Text()}' WHERE id = '{branch.Id()}'"
        );

        using var asked = await ConvertAsync(
            client,
            await client.AgainAsync(branch),
            new { type = "food_truck", stop = StopSteps.Once(day) }
        );

        await Assert
            .That(await asked.ProblemAsync())
            .Contains("its address, its hours")
            .And.DoesNotContain("its next hours");
    }

    /// <summary>
    /// It may put a branch somewhere else, so it asks for what a move asks: whoever has the session is not enough.
    /// </summary>
    [Test]
    public async Task Conversion_AsksForTheRecentProof()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();

        using var refused = await ConvertAsync(
            client,
            branch,
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(branch.Today().AddDays(3)),
                confirms = true,
            }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That((await client.AgainAsync(branch)).Text("type")).IsEqualTo("dining_room");
    }

    /// <summary>It is told how many stops are lost, and nobody else sees the new address.</summary>
    [Test]
    public async Task FoodTruckInService_StaysSomewhere_OnceItsStopsAreGivenUp()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await TruckInServiceAsync(client);

        using var asked = await ConvertAsync(client, truck, Dining(confirms: false));
        using var converted = await ConvertAsync(client, truck, Dining(confirms: true));
        var branch = await client.AgainAsync(truck);

        await Assert.That(asked.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert
            .That(await asked.ProblemAsync())
            .Contains("branches.branch.stops_are_lost")
            .And.Contains("the 2 stops");
        await Assert.That(converted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((branch.Text("type"), branch.Text("state"))).IsEqualTo(("dining_room", "inService"));
        await Assert.That(branch.GetProperty("address").Text("street")).IsEqualTo("Honduras");
        await Assert.That(branch.GetProperty("isAddressPublic").GetBoolean()).IsFalse();
        await Assert.That(branch.StopsOf()).IsEmpty();
        await Assert
            .That(branch.GetProperty("schedule").GetProperty("hours").ValueKind)
            .IsEqualTo(JsonValueKind.Object);
    }

    /// <summary>Whoever confirms saw two stops, and by then there were three.</summary>
    [Test]
    public async Task StopLoadedMeanwhile_MakesTheConversionFail()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await TruckInServiceAsync(client);
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(9)));

        using var late = await ConvertAsync(client, truck, Dining(confirms: true));

        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await late.ProblemAsync()).Contains("branches.schedule.changed");
        await Assert.That((await client.AgainAsync(truck)).StopsOf().Length).IsEqualTo(3);
    }

    [Test]
    public async Task ConversionWithoutWhatItNeeds_IsRefused()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var truck = await client.TruckAsync();
        var stop = StopSteps.Once(branch.Today().AddDays(1));

        foreach (
            var (of, body, says) in new (JsonElement, object, string)[]
            {
                (branch, new { type = "food_truck" }, "branches.branch.needed_to_convert"),
                (truck, new { type = "dining_room" }, "branches.branch.needed_to_convert"),
                (truck, new { type = "dining_room", stop }, "branches.branch.needed_to_convert"),
                (truck, new { type = "dining_room", address = Honduras }, "\"errors\":[{\"field\":\"hours\""),
                (branch, new { type = "stand" }, "branches.type.nothing_to_convert"),
                (branch, new { type = "spaceship", stop }, "branches.type.unknown"),
            }
        )
        {
            using var refused = await ConvertAsync(client, of, body);
            await Assert.That((int)refused.StatusCode).IsBetween(400, 422);
            await Assert.That(await refused.ProblemAsync()).Contains(says);
        }
    }

    [Test]
    public async Task FirstStopFarFromItsCity_IsConfirmed()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        object Far(bool confirmsDistance) =>
            new
            {
                date = branch.Today().AddDays(1).Text(),
                hours = new { from = "12:00", to = "15:00" },
                isPublic = true,
                place = new
                {
                    name = "Plaza",
                    locality = BranchSteps.BuenosAires,
                    point = new { latitude = -31.42, longitude = -64.19 },
                },
                confirmsDistance,
            };

        using var asked = await ConvertAsync(client, branch, new { type = "food_truck", stop = Far(false) });
        using var confirmed = await ConvertAsync(client, branch, new { type = "food_truck", stop = Far(true) });

        await Assert.That(await asked.ProblemAsync()).Contains("branches.branch.point_is_far");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>Other modules hear what it is now, whichever way it went.</summary>
    [Test]
    public async Task Conversion_IsToldToOthers()
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var branch = await client.WorkingAsync();
        var before = await ToldAsync();

        using var gone = await ConvertAsync(
            client,
            branch,
            new
            {
                type = "food_truck",
                stop = StopSteps.Once(branch.Today().AddDays(3)),
                confirms = true,
            }
        );
        gone.EnsureSuccessStatusCode();
        var goes = await ToldAsync();
        using var back = await ConvertAsync(client, await client.AgainAsync(branch), Dining(confirms: true));
        back.EnsureSuccessStatusCode();

        await Assert.That((before, goes, await ToldAsync())).IsEqualTo((0L, 1L, 2L));

        Task<long> ToldAsync() =>
            app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject = 'frappe.branches.branch.changed.v1'"
            );
    }

    [Test]
    public async Task BranchClosedForGood_OrATypeNobodyChooses_IsNotConverted()
    {
        const string Retired = "no_longer_a_truck";
        await app.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO branches.branch_types
            SELECT (jsonb_populate_record(type, '{"id": "{{Retired}}", "is_retired": true}')).*
            FROM branches.branch_types AS type WHERE id = 'food_truck'
            """
        );
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = await client.WorkingAsync();
        var truck = await TruckInServiceAsync(client);
        var stop = StopSteps.Once(branch.Today().AddDays(1));

        using var retired = await ConvertAsync(client, branch, new { type = Retired, stop });
        await app.CloseForGoodAsync(branch.Id());
        await app.CloseForGoodAsync(truck.Id());
        using var closed = await ConvertAsync(
            client,
            branch,
            new
            {
                type = "food_truck",
                stop,
                confirms = true,
            }
        );
        using var closedTruck = await ConvertAsync(client, truck, Dining(confirms: true));

        await Assert.That(await retired.ProblemAsync()).Contains("branches.type.unknown");
        await Assert.That(await closed.ProblemAsync()).Contains("branches.branch.closed_for_good");
        await Assert.That(await closedTruck.ProblemAsync()).Contains("branches.branch.closed_for_good");
    }

    [Test]
    public async Task HoursThatOpenOnNoDay_DoNotConvertOneInService()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await TruckInServiceAsync(client);
        var closed = BranchSteps.Days.ToDictionary(day => day, _ => new { kind = "closed" }, StringComparer.Ordinal);

        using var refused = await ConvertAsync(
            client,
            truck,
            new
            {
                type = "dining_room",
                address = Honduras,
                hours = new { week = closed },
                confirms = true,
            }
        );

        await Assert.That(await refused.ProblemAsync()).Contains("branches.branch.required_in_service");
        await Assert.That((await client.AgainAsync(truck)).Text("type")).IsEqualTo("food_truck");
    }

    /// <summary>The hours it brings are looked at as any others.</summary>
    [Test]
    public async Task FoodTruck_DoesNotBringAMomentThatNobodyOffers()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await TruckInServiceAsync(client);
        var hours = JsonSerializer.SerializeToNode(BranchSteps.Palermo(), JsonSerializerOptions.Web)!.AsObject();
        hours["moments"] = System.Text.Json.Nodes.JsonNode.Parse(
            """[{"moment":"siesta","days":["monday"],"hours":{"from":"10:00","to":"11:00"}}]"""
        );

        using var refused = await ConvertAsync(
            client,
            truck,
            new
            {
                type = "dining_room",
                address = Honduras,
                hours,
                confirms = true,
            }
        );

        await Assert.That(await refused.ProblemAsync()).Contains("moments");
        await Assert.That((await client.AgainAsync(truck)).Text("type")).IsEqualTo("food_truck");
    }

    private static object Dining(bool confirms) =>
        new
        {
            type = "dining_room",
            address = Honduras,
            hours = BranchSteps.Palermo(),
            confirms,
        };

    private static async Task<JsonElement> TruckInServiceAsync(HttpClient client)
    {
        var truck = await client.TruckAsync();
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(3)));
        await client.StopAsync(truck, StopSteps.Weekly(truck.Today().AddDays(1)));
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();
        return await client.AgainAsync(truck);
    }

    /// <summary>As somebody who read the branch and its schedule that way.</summary>
    private static Task<HttpResponseMessage> ConvertAsync(HttpClient client, JsonElement branch, object body)
    {
        var sent = JsonSerializer.SerializeToNode(body, JsonSerializerOptions.Web)!.AsObject();
        sent["expectedScheduleVersion"] = branch.GetProperty("schedule").GetProperty("version").GetInt64();
        return client.ActAsync(HttpMethod.Post, branch, "conversion", sent);
    }
}
