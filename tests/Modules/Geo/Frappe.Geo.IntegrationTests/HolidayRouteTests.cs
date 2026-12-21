using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>What anyone reads of the holidays, whatever the job has loaded.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class HolidayRouteTests(GeoApp app)
{
    [Test]
    public async Task YearWithNoCalendar_IsDeclaredMissing_NotFreeOfHolidays()
    {
        var list = await GetAsync("v1/countries/AR/holidays?from=2090-03-01&to=2091-02-28");

        await Assert.That(list.GetProperty("holidays").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(list.GetProperty("missing").EnumerateArray().Select(gap => gap.GetProperty("year").GetInt32()))
            .IsEquivalentTo([2090, 2091]);
    }

    [Test]
    [Arguments("locality=ar-14014010", "AR-140077")]
    [Arguments("division=AR-140154", "AR-140154")]
    [Arguments("division=AR-140077", "AR-140077")]
    public async Task Place_AddsTheCalendarsOfItsProvinceAndOfItsMunicipality(string place, string municipality)
    {
        // A locality names its government; a municipality is one even when no locality of the file names it.
        var list = await GetAsync($"v1/countries/AR/holidays?from=2090-01-01&to=2090-12-31&{place}");

        await Assert
            .That(HolidayJobTests.Places(list.GetProperty("missing")))
            .IsEquivalentTo(["AR", "AR-14", municipality], CollectionOrdering.Matching);
    }

    [Test]
    public async Task PlaceOfACalendar_ComesWithItsNameAndItsLevel_SoNobodyAsksForItAgain()
    {
        var list = await GetAsync("v1/countries/AR/holidays?from=2090-01-01&to=2090-12-31&division=AR-140154");

        // The country, the province and the municipality, each as a place to show: no code alone.
        var places = list.GetProperty("missing")
            .EnumerateArray()
            .Select(gap => gap.GetProperty("place"))
            .Select(place =>
                $"{place.GetProperty("code").GetString()}|{place.GetProperty("name").GetString()}|{place.GetProperty("kind").GetProperty("code").GetString()}"
            );
        await Assert
            .That(places)
            .IsEquivalentTo(
                ["AR|Argentina|country", "AR-14|Córdoba|province", "AR-140154|Saldán|municipality"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments("division=AR-14")]
    [Arguments("division=AR-14014")]
    [Arguments("locality=AR-14007240")]
    public async Task PlaceWithNoGovernmentOfItsOwn_AddsOnlyTheCalendarOfItsProvince(string place)
    {
        // A province; a department, which governs nothing; a locality that names no government.
        var list = await GetAsync($"v1/countries/AR/holidays?from=2090-01-01&to=2090-12-31&{place}");

        await Assert
            .That(HolidayJobTests.Places(list.GetProperty("missing")))
            .IsEquivalentTo(["AR", "AR-14"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("locality=AR-00000000", HttpStatusCode.NotFound, "geo.locality.not_found", "'locality'")]
    [Arguments("locality=AR-14", HttpStatusCode.NotFound, "geo.locality.not_found", "'locality'")]
    [Arguments("division=AR-14014010", HttpStatusCode.NotFound, "geo.division.not_found", "'division'")]
    [Arguments(
        "division=AR-14&locality=AR-14014010",
        HttpStatusCode.BadRequest,
        "geo.holidays.place_invalid",
        "locality"
    )]
    public async Task PlaceThatIsNotOne_OrTwoAtOnce_IsRefused_AndTheAnswerSaysWhichOne(
        string place,
        HttpStatusCode status,
        string code,
        string named
    )
    {
        using var client = app.Http();

        using var response = await client.GetAsync(
            new Uri($"v1/countries/AR/holidays?from=2090-01-01&to=2090-12-31&{place}", UriKind.Relative)
        );

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert.That(problem.GetRawText()).Contains(code);
        await Assert.That(problem.GetRawText()).Contains(named);
    }

    [Test]
    [Arguments("v1/countries/AR/holidays?from=2027-01-01&to=2028-01-02", "geo.holidays.span_invalid")]
    [Arguments("v1/countries/AR/holidays?from=2027-02-01&to=2027-01-01", "geo.holidays.span_invalid")]
    [Arguments("v1/countries/AR/holidays?from=1-1-2027&to=2027-02-01", "geo.query.date_invalid")]
    public async Task SpanThatIsNotOne_IsRefused(string route, string code)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains(code);
    }

    [Test]
    [Arguments("v1/countries/AR/holidays?to=2027-02-01", "from")]
    [Arguments("v1/countries/AR/holidays?from=2027-02-01", "to")]
    public async Task DayThatIsNotSent_IsRefused_AndNamed(string route, string field)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadAsStringAsync();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem).Contains($"\"{field}\"");
        await Assert.That(problem).Contains("geo.query.date_invalid");
    }

    [Test]
    [Arguments("v1/countries/FR/holidays?from=2027-01-01&to=2027-02-01")]
    [Arguments("v1/countries/AR/holidays?from=2027-01-01&to=2027-02-01&division=AR-99")]
    public async Task PlaceThatIsNotListed_IsNotFound(string route)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
