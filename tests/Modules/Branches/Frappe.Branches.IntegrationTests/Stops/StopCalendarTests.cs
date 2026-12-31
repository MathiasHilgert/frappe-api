using System.Net;
using System.Text.Json;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>Stops at both ends of the calendar, and the ones that passed.</summary>
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class StopCalendarTests(BranchesApp app)
{
    private const string Last = "9999-12-31";
    private const string First = "0001-01-01";

    private static object Honduras { get; } = new
    {
        locality = BranchSteps.BuenosAires,
        street = "Honduras",
        number = "5500",
        foundBy = "byHand",
    };

    /// <summary>
    /// A date at the end of the calendar is too far, and one at its beginning passed: neither is a fault of the server. A Monday
    /// after the last day may as well be one that never comes.
    /// </summary>
    [Test]
    [Arguments("add", Last, "22:00", "23:00", null, "date_too_far")]
    [Arguments("set", Last, "22:00", "23:00", null, "date_too_far")]
    [Arguments("convert", Last, "22:00", "23:00", null, "date_too_far")]
    [Arguments("add", Last, "12:00", "13:00", "monday", "branches.")]
    [Arguments("set", Last, "12:00", "13:00", "monday", "branches.")]
    [Arguments("convert", Last, "12:00", "13:00", "monday", "branches.")]
    [Arguments("add", First, "12:00", "13:00", null, "passed")]
    [Arguments("set", First, "12:00", "13:00", null, "passed")]
    [Arguments("convert", First, "12:00", "13:00", null, "passed")]
    [Arguments("add", Last, "12:00", "13:00", null, "date_too_far")]
    [Arguments("add", Last, "12:00", "13:00", "friday", "date_too_far")]
    [Arguments("add", First, "12:00", "13:00", "monday", "passed")]
    public async Task StopAtAnEndOfTheCalendar_IsRefused(
        string how,
        string day,
        string from,
        string to,
        string? weekday,
        string says
    )
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var branch = how is "convert" ? await client.NewAsync() : await client.TruckAsync();
        object stop = weekday is null
            ? new
            {
                date = day,
                hours = new { from, to },
                isPublic = true,
                place = StopSteps.Square,
            }
            : new
            {
                repeats = new { weekday, from = day },
                hours = new { from, to },
                isPublic = true,
                place = StopSteps.Square,
            };

        using var refused = await SendAsync();
        var problem = await refused.ProblemAsync();

        // Together, so that a failure tells the status that was answered.
        await Assert.That($"{(int)refused.StatusCode} {problem}").StartsWith("4").And.Contains(says);

        async Task<HttpResponseMessage> SendAsync()
        {
            if (how is "add")
                return await client.PostAsync(branch, "stops", stop);

            if (how is "convert")
                return await ConvertAsync(client, branch, new { type = "food_truck", stop });

            var loaded = await client.StopAsync(branch, StopSteps.Once(branch.Today().AddDays(3)));
            return await client.PutAsync(await client.AgainAsync(branch), $"stops/{loaded.Id()}", stop);
        }
    }

    /// <summary>The rest of the routes that take a date.</summary>
    [Test]
    [Arguments(Last)]
    [Arguments(First)]
    public async Task OtherDatesAtAnEndOfTheCalendar_AreNoFaultOfTheServer(string day)
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var weekly = await client.StopAsync(truck, StopSteps.Weekly(truck.Today().AddDays(1)));
        truck = await client.AgainAsync(truck);
        var branch = await client.WorkingAsync();

        List<string> failed = [];
        foreach (var (of, method, path, body) in Routes(day, branch, truck, weekly.Id()))
        {
            using var answer = await client.ActAsync(method, of, path, body, VersionOf(of, path));
            if ((int)answer.StatusCode >= 500)
                failed.Add($"{method} {path}");
        }

        foreach (var (path, body) in Starts(day, branch))
        {
            using var answer = await client.LoadAsync(path, body);
            if ((int)answer.StatusCode >= 500)
                failed.Add(path);
        }

        await Assert.That(failed).IsEmpty();
    }

    /// <summary>The ones to come are cancelled, and the ones that passed stay.</summary>
    [Test]
    public async Task FoodTruckThatStaysSomewhere_KeepsTheStopsThatPassed()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var today = truck.Today();
        var once = await client.StopAsync(truck, StopSteps.Once(today.AddDays(3)));
        await client.StopAsync(truck, StopSteps.Weekly(today.AddDays(1)));

        // Days pass: the single one was ten days ago.
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.stops
            SET first_day = '{today.AddDays(-10).Text()}', final_day = '{today.AddDays(-10).Text()}'
            WHERE id = '{once.Id()}'
            """
        );

        using var converted = await ConvertAsync(
            client,
            await client.AgainAsync(truck),
            new
            {
                type = "dining_room",
                address = Honduras,
                hours = BranchSteps.Palermo(),
                confirms = true,
            }
        );
        var kept = await app.ScalarAsOwnerAsync<string>(
            $"SELECT coalesce(string_agg(id::text, ' '), '') FROM branches.stops WHERE schedule_id = '{truck.Id()}'"
        );

        await Assert.That(converted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(kept).IsEqualTo(once.Id().ToString());
    }

    /// <summary>The last day is of the branch, and the rest of its schedule.</summary>
    private static long VersionOf(JsonElement branch, string path) =>
        (path is "last-day" ? branch : branch.GetProperty("schedule")).GetProperty("version").GetInt64();

    private static (JsonElement Of, HttpMethod Method, string Path, object? Body)[] Routes(
        string day,
        JsonElement branch,
        JsonElement truck,
        Guid stop
    )
    {
        var hours = BranchSteps.Palermo();
        return
        [
            (truck, HttpMethod.Put, $"stops/{stop}/cancellations/{day}", new { }),
            (truck, HttpMethod.Delete, $"stops/{stop}/cancellations/{day}", null),
            (truck, HttpMethod.Get, $"opening?at={day}T00:00", null),
            (branch, HttpMethod.Get, $"opening?at={day}T22:00", null),
            (branch, HttpMethod.Put, $"special-dates/{day}", new { hours = new { kind = "closed" } }),
            (branch, HttpMethod.Put, $"special-dates/{day}", new { hours = BranchSteps.Day("22:00-23:00") }),
            (branch, HttpMethod.Delete, $"special-dates/{day}", null),
            (branch, HttpMethod.Put, $"periods/{Guid.CreateVersion7()}", new { firstDay = day }),
            (branch, HttpMethod.Put, $"periods/{Guid.CreateVersion7()}", new { firstDay = day, lastDay = day }),
            (branch, HttpMethod.Put, "next-hours", new { from = day, hours }),
            (branch, HttpMethod.Put, "last-day", new { date = day, reason = "sold" }),
        ];
    }

    private static (string Path, object Body)[] Starts(string day, JsonElement branch)
    {
        var branchIds = new[] { branch.Id() };
        var hours = new { kind = "closed" };
        return
        [
            (
                "branch-special-dates",
                new
                {
                    branchIds,
                    date = day,
                    hours,
                }
            ),
            (
                "branch-periods",
                new
                {
                    branchIds,
                    firstDay = day,
                    lastDay = day,
                }
            ),
        ];
    }

    private static Task<HttpResponseMessage> ConvertAsync(HttpClient client, JsonElement branch, object body)
    {
        var sent = JsonSerializer.SerializeToNode(body, JsonSerializerOptions.Web)!.AsObject();
        sent["expectedScheduleVersion"] = branch.GetProperty("schedule").GetProperty("version").GetInt64();
        return client.ActAsync(HttpMethod.Post, branch, "conversion", sent);
    }
}
