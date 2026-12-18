using System.Text.Json;
using Frappe.Platform.Scheduling;

namespace Frappe.Geo.IntegrationTests;

/// <summary>A country that arrived as files has its holidays kept by the same job, from its rules alone.</summary>
[ClassDataSource<ZedlandApp>(Shared = SharedType.PerClass)]
public sealed class ZedlandHolidayTests(ZedlandApp app)
{
    [Test]
    public async Task CountryWithNoOfficialFile_HasItsHolidaysFromItsRules_AndItsCorrections()
    {
        // 02:30 UTC on January 1st is still December 31st in Zedland: its years are counted where it is.
        var outcome = await app.Launcher.RunAsync(
            "geo.refresh_holidays",
            new DateTimeOffset(2030, 1, 1, 2, 30, 0, TimeSpan.Zero),
            CancellationToken.None
        );

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        var first = await GetAsync("v1/countries/ZZ/holidays?from=2029-01-01&to=2029-12-31");
        await Assert.That(HolidayJobTests.Status(first, 2029)).IsEqualTo("provisional");
        await Assert
            .That(HolidayJobTests.Holiday(first, "pi-day").GetProperty("date").GetString())
            .IsEqualTo("2029-03-14");
        await Assert.That(HolidayJobTests.Holiday(first, "pi-day").GetProperty("isDayOff").GetBoolean()).IsTrue();
        await Assert
            .That(HolidayJobTests.Holiday(first, "sale").GetProperty("date").GetString())
            .IsEqualTo("2029-11-30");
        await Assert
            .That(HolidayJobTests.Holiday(first, "sale").GetProperty("categoryName").GetString())
            .IsEqualTo("Shopping day");

        var corrected = await GetAsync("v1/countries/ZZ/holidays?from=2031-01-01&to=2031-12-31");
        await Assert.That(HolidayJobTests.Status(corrected, 2031)).IsEqualTo("reviewed");
        var moved = HolidayJobTests.Holiday(corrected, "pi-day");
        await Assert.That(moved.GetProperty("date").GetString()).IsEqualTo("2031-03-15");
        await Assert.That(moved.GetProperty("originalDate").GetString()).IsEqualTo("2031-03-14");
        await Assert.That(moved.GetProperty("isProvisional").GetBoolean()).IsFalse();

        var beyond = await GetAsync("v1/countries/ZZ/holidays?from=2032-01-01&to=2032-12-31");
        await Assert.That(beyond.GetProperty("missing")[0].GetProperty("year").GetInt32()).IsEqualTo(2032);
    }

    [Test]
    [Arguments("division=AR-14")]
    [Arguments("locality=AR-14014010")]
    public async Task PlaceOfAnotherCountry_IsNotFoundUnderThisOne(string place)
    {
        using var client = app.Http();
        using var own = await client.GetAsync(
            new Uri($"v1/countries/AR/holidays?from=2029-01-01&to=2029-12-31&{place}", UriKind.Relative)
        );
        using var other = await client.GetAsync(
            new Uri($"v1/countries/ZZ/holidays?from=2029-01-01&to=2029-12-31&{place}", UriKind.Relative)
        );

        // The place is a real one, so the answer under its own country says the 404 is about the country.
        await Assert.That(own.StatusCode).IsEqualTo(System.Net.HttpStatusCode.OK);
        await Assert.That(other.StatusCode).IsEqualTo(System.Net.HttpStatusCode.NotFound);
    }

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
