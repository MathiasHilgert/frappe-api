using System.Globalization;
using System.Text.Json;

namespace Frappe.Branches.IntegrationTests.Stops;

/// <summary>What an owner does with a food truck, over HTTP.</summary>
internal static class StopSteps
{
    public static object Square { get; } = new
    {
        name = "Plaza Serrano",
        street = "Serrano 1500",
        locality = BranchSteps.BuenosAires,
        point = new { latitude = -34.5885, longitude = -58.4304 },
    };

    public static string Text(this DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static object Once(DateOnly day, string from = "12:00", string to = "15:00", bool isPublic = true) =>
        new
        {
            date = day.Text(),
            hours = new { from, to },
            isPublic,
            place = Square,
        };

    public static object Weekly(DateOnly first, DateOnly? until = null, string from = "12:00", string to = "15:00") =>
        new
        {
            repeats = new
            {
                weekday = BranchSteps.Days[((int)first.DayOfWeek + 6) % 7],
                from = first.Text(),
                until = until?.Text(),
            },
            hours = new { from, to },
            isPublic = true,
            place = Square,
        };

    /// <summary>A food truck in preparation.</summary>
    public static Task<JsonElement> TruckAsync(this HttpClient client, string name = "Camión") =>
        client.NewAsync(name, "food_truck");

    public static async Task<JsonElement> StopAsync(this HttpClient client, JsonElement truck, object stop)
    {
        using var added = await client.PostAsync(truck, "stops", stop);
        added.EnsureSuccessStatusCode();
        return await added.JsonAsync();
    }

    public static Task<JsonElement> AgainAsync(this HttpClient client, JsonElement branch) =>
        client.JsonAsync($"branches/{branch.Id()}");

    public static JsonElement[] StopsOf(this JsonElement branch) =>
        [.. branch.GetProperty("schedule").GetProperty("stops").EnumerateArray()];
}
