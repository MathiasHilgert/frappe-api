using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Platform.Testing;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>Where a food truck goes, over HTTP.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class StopTests(BranchesApp app)
{
    private static readonly string[] Delivery = ["pickup", "delivery"];

    /// <summary>As the address: showing it asks who they are, and hiding it depends on nothing that was read.</summary>
    [Test]
    public async Task PlaceOfAStop_IsShownWithTheRecentProof_AndHiddenWithout()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        using var proven = app.ProvenOwner(business);
        var truck = await client.TruckAsync();
        var day = truck.Today().AddDays(3);
        var stop = await client.StopAsync(truck, StopSteps.Once(day, isPublic: false));
        var read = await client.AgainAsync(truck);
        var route = $"stops/{stop.Id()}/publication";
        var version = read.GetProperty("schedule").GetProperty("version").GetInt64();

        using var unproven = await client.ActAsync(HttpMethod.Post, read, route, version: version);
        using var byTheWay = await client.PutAsync(read, $"stops/{stop.Id()}", StopSteps.Once(day));
        using var published = await proven.ActAsync(HttpMethod.Post, read, route, version: version);
        var shown = await client.AgainAsync(truck);
        using var hidden = await client.DeleteAsync(BranchSteps.At($"branches/{truck.Id()}/{route}"));
        var after = await client.AgainAsync(truck);

        await Assert.That(unproven.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await byTheWay.ProblemAsync()).Contains("branches.stop.shown_apart");
        await Assert.That(published.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(shown.StopsOf().Single().GetProperty("isPublic").GetBoolean()).IsTrue();
        await Assert.That(hidden.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.StopsOf().Single().GetProperty("isPublic").GetBoolean()).IsFalse();
    }

    /// <summary>
    /// It counts for the maximum, and whoever loads the page again has to find it to bring it back or take it away.
    /// </summary>
    [Test]
    public async Task StopWithItsOnlyVisitCancelled_IsStillThere_ToBringBack()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var day = truck.Today().AddDays(3);
        var stop = await client.StopAsync(truck, StopSteps.Weekly(day, until: day));
        var route = $"stops/{stop.Id()}/cancellations/{day.Text()}";

        using var cancelled = await client.PutAsync(await client.AgainAsync(truck), route, new { });
        cancelled.EnsureSuccessStatusCode();
        var read = await client.AgainAsync(truck);
        using var restored = await client.ClearAsync(read, route);
        restored.EnsureSuccessStatusCode();
        var after = await client.AgainAsync(truck);

        await Assert.That(read.StopsOf().Single().Id()).IsEqualTo(stop.Id());
        await Assert
            .That(read.StopsOf().Single().GetProperty("repeats").GetProperty("cancelled").GetRawText())
            .Contains(day.Text());
        await Assert.That(after.StopsOf().Single().Id()).IsEqualTo(stop.Id());
    }

    /// <summary>
    /// It may be the home of whoever closed it: it is hidden all the same, and others hear it, as they do of an
    /// address. So it is when its last day passed and nobody wrote it down yet. Of one in preparation they never heard.
    /// </summary>
    [Test]
    [Arguments("closed", 1)]
    [Arguments("ended", 1)]
    [Arguments("inPreparation", 0)]
    public async Task PlaceOfAStop_IsHidden_AndToldToWhoeverHeardOfIt(string state, int told)
    {
        var business = await app.NewTenantAsync();
        using var client = app.ProvenOwner(business);
        var truck = await client.TruckAsync();
        var stop = await client.StopAsync(truck, StopSteps.Weekly(truck.Today()));
        if (state is not "inPreparation")
            await DoAsync("launch");

        if (state is "closed")
            await DoAsync("closure", new { reason = "sold" });
        else if (state is "ended")
            await app.ExecuteAsOwnerAsync(
                $"UPDATE branches.branches SET last_day = current_date - 3, closing_reason = 'sold' WHERE id = '{truck.Id()}'"
            );

        var before = await ToldAsync();
        using var hidden = await HideAsync(stop.Id());
        using var again = await HideAsync(stop.Id());
        using var unknown = await HideAsync(Guid.CreateVersion7());

        await Assert
            .That((hidden.StatusCode, again.StatusCode, unknown.StatusCode))
            .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NotFound));
        await Assert.That(await ToldAsync() - before).IsEqualTo(told);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<bool>(
                    $"SELECT bool_or(is_public) FROM branches.stops WHERE schedule_id = '{truck.Id()}'"
                )
            )
            .IsFalse();

        async Task DoAsync(string act, object? body = null)
        {
            using var done = await client.ActAsync(HttpMethod.Post, await client.AgainAsync(truck), act, body);
            done.EnsureSuccessStatusCode();
        }

        Task<HttpResponseMessage> HideAsync(Guid id) =>
            client.DeleteAsync(BranchSteps.At($"branches/{truck.Id()}/stops/{id}/publication"));

        Task<long> ToldAsync() =>
            app.ScalarAsOwnerAsync<long>(
                $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject LIKE '%schedule.changed%'"
            );
    }

    [Test]
    public async Task FoodTruck_IsPutInServiceWithAStop_AndIsOpenAtIt()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var day = truck.Today().AddDays(3);

        using var early = await client.ActAsync(HttpMethod.Post, truck, "launch");
        using var added = await client.PostAsync(truck, "stops", StopSteps.Once(day));
        var stop = await added.JsonAsync();
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        var read = await client.AgainAsync(truck);
        var there = (await client.JsonAsync($"branches/{truck.Id()}/opening?at={day.Text()}T13:00")).GetProperty(
            "opening"
        );

        await Assert.That(truck.Line("missing")).IsEqualTo("stops");
        await Assert
            .That(await early.ProblemAsync())
            .Contains("branches.branch.not_ready")
            .And.Contains("service: stops");
        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(added.Headers.Location!.OriginalString).EndsWith($"/stops/{stop.Id()}");
        await Assert.That(launched.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That((read.Text("state"), read.StopsOf().Single().Id())).IsEqualTo(("inService", stop.Id()));
        await Assert.That(read.GetProperty("opening").GetProperty("stopId").GetGuid()).IsEqualTo(stop.Id());
        await Assert.That(there.GetProperty("branch").GetProperty("isOpen").GetBoolean()).IsTrue();
        await Assert.That(there.GetProperty("branch").Text("decidedBy")).IsEqualTo("stop");
        await Assert.That(there.GetProperty("stopId").GetGuid()).IsEqualTo(stop.Id());
        var place = read.StopsOf().Single().GetProperty("place");
        await Assert
            .That((place.Text("name"), place.Text("street"), place.GetProperty("locality").Text("code")))
            .IsEqualTo(("Plaza Serrano", "Serrano 1500", BranchSteps.BuenosAires));
    }

    /// <summary>It may be somebody's home: the table, the audit and what others hear do not say it.</summary>
    [Test]
    public async Task PlaceOfAStop_IsKeptEncrypted_AndNobodyElseHearsIt()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var truck = await client.TruckAsync();
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(3), isPublic: false));
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();

        var stored = await app.ScalarAsOwnerAsync<string>(
            $"SELECT string_agg(place, ' ') FROM branches.stops WHERE schedule_id = '{truck.Id()}'"
        );
        var audited = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM platform.audit_entries AS e WHERE tenant_id = '{business}' AND e::text LIKE '%Serrano%'"
        );
        var told = await app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND payload::text LIKE '%Serrano%'"
        );

        await Assert.That(stored).IsNotNull().And.DoesNotContain("Serrano");
        await Assert.That((audited, told)).IsEqualTo((0L, 0L));
    }

    [Test]
    public async Task WeeklyStop_IsCancelledOneDay_ChangedAndDeleted()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var first = truck.Today().AddDays(2);
        var stop = await client.StopAsync(truck, StopSteps.Weekly(first));
        var second = first.AddDays(7).Text();

        using var cancelled = await client.PutAsync(
            await client.AgainAsync(truck),
            $"stops/{stop.Id()}/cancellations/{second}",
            new { }
        );
        var without = await client.AgainAsync(truck);
        using var restored = await client.ClearAsync(without, $"stops/{stop.Id()}/cancellations/{second}");
        using var changed = await client.PutAsync(
            await client.AgainAsync(truck),
            $"stops/{stop.Id()}",
            StopSteps.Weekly(first, until: first.AddDays(14), "20:00", "02:00")
        );
        var after = await client.AgainAsync(truck);
        using var stale = await client.ClearAsync(without, $"stops/{stop.Id()}");
        using var deleted = await client.ClearAsync(after, $"stops/{stop.Id()}");
        var none = await client.AgainAsync(truck);

        await Assert.That(cancelled.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(without.StopsOf().Single().GetProperty("repeats").Line("cancelled")).IsEqualTo(second);
        await Assert.That(restored.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var shown = after.StopsOf().Single();
        await Assert.That(shown.Id()).IsEqualTo(stop.Id());
        await Assert.That(shown.GetProperty("hours").Text("to")).IsEqualTo("02:00");
        await Assert.That(shown.GetProperty("repeats").Text("until")).IsEqualTo(first.AddDays(14).Text());
        await Assert.That(shown.GetProperty("repeats").GetProperty("cancelled").GetArrayLength()).IsEqualTo(0);
        await Assert.That(stale.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(none.StopsOf()).IsEmpty();
    }

    /// <summary>Two people load the same hour at once, and it is in one place.</summary>
    [Test]
    public async Task ManyWhoLoadTheSameHourAtOnce_LeaveOneStop()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var day = truck.Today().AddDays(4);

        var tries = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => client.PostAsync(truck, "stops", StopSteps.Once(day)))
        );

        await Assert.That(tries.Count(one => one.StatusCode is HttpStatusCode.Created)).IsEqualTo(1);
        await Assert.That((await client.AgainAsync(truck)).StopsOf().Length).IsEqualTo(1);
        foreach (var refused in tries)
            refused.Dispose();
    }

    [Test]
    [Arguments("""{}""", "platform.request")]
    [Arguments("""{"date":"DAY","hours":{"from":"12:00","to":"15:00"},"place":PLACE}""", "platform.request")]
    [Arguments(
        """{"date":"DAY","hours":{"from":"12:00","to":"12:00"},"isPublic":true,"place":PLACE}""",
        "has_no_length"
    )]
    [Arguments("""{"date":"DAY","isPublic":true,"place":PLACE}""", "hours")]
    [Arguments("""{"date":"DAY","hours":{"from":"12:00","to":"15:00"},"isPublic":true}""", "place")]
    [Arguments(
        """{"hours":{"from":"12:00","to":"15:00"},"isPublic":true,"place":PLACE}""",
        "branches.stop.when_invalid"
    )]
    [Arguments(
        """{"date":"DAY","repeats":{"weekday":"monday","from":"DAY"},"hours":{"from":"12:00","to":"15:00"},"isPublic":true,"place":PLACE}""",
        "branches.stop.when_invalid"
    )]
    [Arguments(
        """{"repeats":{"weekday":"monday, tuesday","from":"DAY"},"hours":{"from":"12:00","to":"15:00"},"isPublic":true,"place":PLACE}""",
        "branches.stop.when_invalid"
    )]
    [Arguments(
        """{"repeats":{"weekday":2,"from":"DAY"},"hours":{"from":"12:00","to":"15:00"},"isPublic":true,"place":PLACE}""",
        "platform.request"
    )]
    [Arguments(
        """{"repeats":{"weekday":"monday","from":"DAY","until":"2020-01-01"},"hours":{"from":"12:00","to":"15:00"},"isPublic":true,"place":PLACE}""",
        "branches.stop.never"
    )]
    public async Task StopThatCannotBeRead_IsRefused(string body, string says)
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var place = JsonSerializer.Serialize(StopSteps.Square);
        var sent = JsonNode.Parse(
            body.Replace("PLACE", place, StringComparison.Ordinal)
                .Replace("DAY", truck.Today().AddDays(1).Text(), StringComparison.Ordinal)
        )!;

        using var refused = await client.PostAsync(truck, "stops", sent);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.ProblemAsync()).Contains(says);
    }

    [Test]
    public async Task StopAtTheEndOfTheCalendar_IsRefused_AndNeverFails()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var stop = await client.StopAsync(truck, StopSteps.Weekly(truck.Today().AddDays(1)));
        var read = await client.AgainAsync(truck);
        var end = DateOnly.MaxValue;

        using var once = await client.PostAsync(truck, "stops", StopSteps.Once(end, "22:00", "23:00"));
        using var weekly = await client.PostAsync(truck, "stops", StopSteps.Weekly(end));
        using var changed = await client.PutAsync(read, $"stops/{stop.Id()}", StopSteps.Once(end, "22:00", "02:00"));
        using var cancelled = await client.PutAsync(read, $"stops/{stop.Id()}/cancellations/{end.Text()}", new { });

        foreach (var refused in new[] { once, weekly, changed, cancelled })
            await Assert.That((int)refused.StatusCode).IsBetween(400, 422);
    }

    /// <summary>Only pickup goes on at the square, so that is where the food truck is.</summary>
    [Test]
    public async Task OneWayOfServingThatGoesOn_SaysAtWhichStop()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var today = await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(1)));
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(5)));
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();
        var day = truck.Today().AddDays(1).Text();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO branches.live_changes (id, schedule_id, tenant_id, service, is_open, starts_at, ends_at)
            SELECT gen_random_uuid(), id, tenant_id, 'pickup', true,
                   timestamp '{day} 14:00' AT TIME ZONE 'America/Argentina/Buenos_Aires',
                   timestamp '{day} 16:00' AT TIME ZONE 'America/Argentina/Buenos_Aires'
            FROM branches.schedules WHERE id = '{truck.Id()}'
            """
        );

        var opening = (await client.JsonAsync($"branches/{truck.Id()}/opening?at={day}T15:30")).GetProperty("opening");

        await Assert.That(opening.GetProperty("branch").GetProperty("isOpen").GetBoolean()).IsFalse();
        await Assert
            .That(opening.GetProperty("services").GetProperty("pickup").GetProperty("isOpen").GetBoolean())
            .IsTrue();
        await Assert.That(opening.GetProperty("stopId").GetGuid()).IsEqualTo(today.Id());
    }

    /// <summary>Monday is the first day of the week here, and Sunday the last one.</summary>
    [Test]
    public async Task WeeklyStop_IsOnItsDay_WhicheverItIs()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        List<DateOnly> days = [.. Enumerable.Range(1, 7).Select(number => truck.Today().AddDays(number))];
        foreach (var day in days)
            await client.StopAsync(truck, StopSteps.Weekly(day));
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();

        var stops = (await client.AgainAsync(truck)).StopsOf();

        await Assert
            .That(stops.Select(stop => stop.GetProperty("repeats").Text("weekday")))
            .IsEquivalentTo(days.Select(day => BranchSteps.Days[((int)day.DayOfWeek + 6) % 7]));
        var ids = stops.ToDictionary(
            stop => stop.GetProperty("repeats").Text("from"),
            stop => stop.Id(),
            StringComparer.Ordinal
        );
        foreach (var day in days)
        {
            var asked = await client.JsonAsync($"branches/{truck.Id()}/opening?at={day.AddDays(7).Text()}T13:00");
            await Assert.That(asked.GetProperty("opening").GetProperty("stopId").GetGuid()).IsEqualTo(ids[day.Text()]);
        }
    }

    [Test]
    public async Task StopFarFromItsCity_IsConfirmed()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        object Far(bool confirmsDistance) =>
            new
            {
                date = truck.Today().AddDays(1).Text(),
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

        using var asked = await client.PostAsync(truck, "stops", Far(confirmsDistance: false));
        using var confirmed = await client.PostAsync(truck, "stops", Far(confirmsDistance: true));

        await Assert.That(await asked.ProblemAsync()).Contains("branches.branch.point_is_far");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task OnlyAFoodTruck_HasStops_AndItHasNoAddressNorHours()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var branch = await client.NewAsync();
        var truck = await client.TruckAsync();

        using var stop = await client.PostAsync(branch, "stops", StopSteps.Once(branch.Today().AddDays(1)));
        using var hours = await client.PutAsync(truck, "hours", BranchSteps.Palermo());
        using var closed = await client.PutAsync(
            truck,
            $"special-dates/{truck.Today().AddDays(1).Text()}",
            new { hours = new { kind = "closed" } }
        );
        using var unknown = await client.PutAsync(
            await client.AgainAsync(truck),
            $"stops/{Guid.CreateVersion7()}",
            StopSteps.Once(truck.Today().AddDays(1))
        );

        await Assert.That(await stop.ProblemAsync()).Contains("branches.stop.not_a_food_truck");
        await Assert.That(await hours.ProblemAsync()).Contains("branches.schedule.only_stops");
        await Assert.That(closed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await client.AgainAsync(truck)).StopsOf()).IsEmpty();
    }

    /// <summary>Changing what it offers looks at its hours, and it has none.</summary>
    [Test]
    public async Task FoodTruckInService_ChangesWhatItOffers()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(3)));
        using var launched = await client.ActAsync(HttpMethod.Post, truck, "launch");
        launched.EnsureSuccessStatusCode();

        using var edited = await client.EditAsync(await client.AgainAsync(truck), new { offers = Delivery });

        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>Each stop is a place of the other one.</summary>
    [Test]
    public async Task CopyOfAFoodTruck_GoesNowhereYet()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        await client.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(1)));

        using var copied = await client.PostOnceAsync(
            "branches",
            new
            {
                name = "Otro camión",
                locality = BranchSteps.BuenosAires,
                copyFrom = truck.Id(),
            }
        );
        var copy = await copied.JsonAsync();

        await Assert.That(copied.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That((copy.Text("type"), copy.Line("missing"))).IsEqualTo(("food_truck", "stops"));
        await Assert.That(copy.StopsOf()).IsEmpty();
    }

    [Test]
    public async Task StopsOfAnotherBusiness_AreNotThere()
    {
        using var stranger = app.Owner(await app.NewTenantAsync());
        var truck = await stranger.TruckAsync();
        var stop = await stranger.StopAsync(truck, StopSteps.Once(truck.Today().AddDays(1)));
        using var client = app.Owner(await app.NewTenantAsync());

        using var added = await client.PostAsync(truck, "stops", StopSteps.Once(truck.Today().AddDays(2)));
        using var deleted = await client.ClearAsync(truck, $"stops/{stop.Id()}");

        await Assert
            .That((added.StatusCode, deleted.StatusCode))
            .IsEqualTo((HttpStatusCode.NotFound, HttpStatusCode.NotFound));
        await Assert.That((await stranger.AgainAsync(truck)).StopsOf().Length).IsEqualTo(1);
    }
}
