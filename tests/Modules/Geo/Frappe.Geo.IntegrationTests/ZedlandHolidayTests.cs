using System.Text.Json;
using System.Text.Json.Nodes;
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

        var north = await GetAsync("v1/countries/ZZ/holidays?from=2029-06-01&to=2029-06-30&division=ZZ-1");
        var northDay = HolidayJobTests.Holiday(north, "north-day");
        await Assert.That(northDay.GetProperty("place").GetProperty("code").GetString()).IsEqualTo("ZZ-1");
        await Assert.That(northDay.GetProperty("isProvisional").GetBoolean()).IsFalse();
        await Assert.That(north.GetProperty("missing").GetArrayLength()).IsEqualTo(0);
        await Assert.That(HolidayJobTests.Strings(first.GetProperty("holidays"), "key")).DoesNotContain("north-day");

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

    [Test]
    [DependsOn(nameof(CountryWithNoOfficialFile_HasItsHolidaysFromItsRules_AndItsCorrections))]
    public async Task DivisionThatLeavesTheFile_HasItsCalendarsClosed_AndItsHolidaysAnnouncedAsRemoved()
    {
        // A day of one year that a decree of the North added, and its law.
        var fair = await GetAsync("v1/countries/ZZ/holidays?from=2030-09-01&to=2030-09-30&division=ZZ-1");
        await Assert
            .That(HolidayJobTests.Holiday(fair, "north-fair").GetProperty("place").GetProperty("code").GetString())
            .IsEqualTo("ZZ-1");

        // The next release of the catalogue has nothing of the North: its calendars close, and say what they lose.
        ZedlandApp.RewriteHolidays(file =>
        {
            var rules = JsonNode.Parse(file)!;
            var northern = rules["rules"]!.AsArray().Single(rule => rule!["division"] is not null);
            rules["rules"]!.AsArray().Remove(northern);
            rules["reviewed"]!.AsArray().RemoveAt(1);
            return rules.ToJsonString();
        });
        var after = await app.Launcher.RunAsync(
            "geo.refresh_holidays",
            new DateTimeOffset(2030, 1, 2, 12, 0, 0, TimeSpan.Zero),
            CancellationToken.None
        );

        await Assert.That(after).IsEqualTo(JobOutcome.Completed);
        var closed = await GetAsync("v1/countries/ZZ/holidays?from=2030-06-01&to=2030-09-30&division=ZZ-1");
        await Assert.That(HolidayJobTests.Strings(closed.GetProperty("holidays"), "key")).DoesNotContain("north-day");
        await Assert.That(HolidayJobTests.Places(closed.GetProperty("missing"))).IsEquivalentTo(["ZZ-1"]);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM geo.outbox_messages WHERE subject = 'frappe.geo.holiday.removed.v1' "
                        + "AND aggregate_id IN ('ZZ-1/2030', 'ZZ-1/2031')"
                )
            )
            .IsEqualTo(3);
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.holiday_calendars WHERE place = 'ZZ-1'"))
            .IsEqualTo(1);

        // The year that was over when the rule left keeps what it had: it is history.
        var history = await GetAsync("v1/countries/ZZ/holidays?from=2029-06-01&to=2029-06-30&division=ZZ-1");
        await Assert.That(HolidayJobTests.Strings(history.GetProperty("holidays"), "key")).Contains("north-day");

        // A year the job did not build this time keeps its calendar: only a place that left the file is closed.
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.holiday_calendars WHERE place = 'ZZ'"))
            .IsEqualTo(4);
        var earlier = await app.Launcher.RunAsync(
            "geo.refresh_holidays",
            new DateTimeOffset(2028, 6, 1, 12, 0, 0, TimeSpan.Zero),
            CancellationToken.None
        );
        await Assert.That(earlier).IsEqualTo(JobOutcome.Completed);
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.holiday_calendars WHERE place = 'ZZ'"))
            .IsEqualTo(5);
    }

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
