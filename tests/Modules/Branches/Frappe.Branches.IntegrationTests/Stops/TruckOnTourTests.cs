using System.Net;

namespace Frappe.Branches.IntegrationTests.Stops;

[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class TruckOnTourTests(BranchesApp app)
{
    /// <summary>
    /// Its own city, a hundred dates and two weekly stops, each in another one: more than Geo names at once.
    /// </summary>
    [Test]
    public async Task Truck_IsRead_ThoughItGoesToMoreCitiesThanGeoNamesAtOnce()
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var truck = await client.TruckAsync();
        var first = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddDays(2);
        var cities = (
            await app.ScalarAsOwnerAsync<string>(
                "SELECT string_agg(id, ',') FROM (SELECT id FROM geo.localities WHERE NOT is_retired AND division LIKE 'AR-06%' ORDER BY id LIMIT 102) AS few"
            )
        )!.Split(',');
        foreach (var (index, city) in cities.Index())
            await client.StopAsync(truck, index < 100 ? Once(first.AddDays(index), city) : Weekly(first, index, city));

        using var read = await client.GetAsync(BranchSteps.At($"branches/{truck.Id()}"));

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((await read.JsonAsync()).StopsOf()).Count().IsEqualTo(cities.Length);
    }

    private static object Once(DateOnly day, string locality) =>
        new
        {
            date = day.Text(),
            hours = new { from = "12:00", to = "15:00" },
            isPublic = true,
            place = new { name = "Plaza", locality },
        };

    private static object Weekly(DateOnly from, int index, string locality) =>
        new
        {
            repeats = new { weekday = "monday", from = from.Text() },
            hours = new { from = $"{index - 84}:00", to = $"{index - 83}:00" },
            isPublic = true,
            place = new { name = "Plaza", locality },
        };
}
