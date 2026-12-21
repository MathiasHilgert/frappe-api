using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The divisions of a country, read under it by code, or listed, narrowed and paged.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class DivisionRouteTests(GeoApp app)
{
    [Test]
    public async Task Province_AnswersWithItsOwnTimeZone()
    {
        var province = await GetAsync("v1/countries/AR/divisions/AR-14");

        await Assert.That(province.GetProperty("code").GetString()).IsEqualTo("AR-14");
        await Assert.That(province.GetProperty("name").GetString()).IsEqualTo("Córdoba");
        await Assert.That(province.GetProperty("kind").GetProperty("code").GetString()).IsEqualTo("province");
        await Assert.That(province.GetProperty("country").GetString()).IsEqualTo("AR");
        await Assert.That(province.GetProperty("timeZone").GetString()).IsEqualTo("America/Argentina/Cordoba");
        await Assert.That(province.GetProperty("parent").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(CountryRouteTests.Chain(province)).IsEmpty();
    }

    [Test]
    [Arguments("en", "Province")]
    [Arguments("es", "Provincia")]
    public async Task Level_ComesWithItsName_InTheLanguageOfTheRequest(string language, string name)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.Add("Accept-Language", language);

        var division = await client.GetFromJsonAsync<JsonElement>(
            new Uri("v1/countries/AR/divisions/AR-14014", UriKind.Relative)
        );
        var holidays = await client.GetFromJsonAsync<JsonElement>(
            new Uri("v1/countries/AR/holidays?from=2090-01-01&to=2090-12-31&division=AR-14", UriKind.Relative)
        );

        await Assert
            .That(division.GetProperty("parent").GetProperty("kind").GetProperty("name").GetString())
            .IsEqualTo(name);
        var places = holidays.GetProperty("missing").EnumerateArray().Select(gap => gap.GetProperty("place"));
        await Assert
            .That(places.Select(place => place.GetProperty("kind").GetProperty("name").GetString()!))
            .IsEquivalentTo([string.Equals(language, "es", StringComparison.Ordinal) ? "País" : "Country", name]);
    }

    [Test]
    [Arguments("AR-14014", "America/Argentina/Cordoba")]
    [Arguments("AR-94015", "America/Argentina/Ushuaia")]
    [Arguments("AR-908063", "America/Argentina/Tucuman")]
    public async Task DivisionBelowAProvince_InheritsItsTimeZone(string code, string zone)
    {
        var division = await GetAsync($"v1/countries/AR/divisions/{code}");

        await Assert.That(division.GetProperty("timeZone").GetString()).IsEqualTo(zone);
    }

    [Test]
    public async Task Division_IsReadHoweverItsCodeIsWritten_AndHasNoLinkButItsParent()
    {
        var department = await GetAsync("v1/countries/ar/divisions/ar-14014");

        await Assert.That(department.GetProperty("code").GetString()).IsEqualTo("AR-14014");
        await Assert.That(department.GetProperty("kind").GetProperty("code").GetString()).IsEqualTo("department");
        await Assert
            .That(CountryRouteTests.Named(department.GetProperty("parent")))
            .IsEqualTo("AR-14 Córdoba (province)");
        await Assert.That(CountryRouteTests.Chain(department)).IsEquivalentTo(["AR-14 Córdoba (province)"]);
        await Assert.That(department.TryGetProperty("municipality", out _)).IsFalse();
    }

    [Test]
    [Arguments("v1/countries/AR/divisions/AR-00")]
    [Arguments("v1/countries/FR/divisions/AR-14")]
    [Arguments("v1/countries/AR/divisions/AR-14014010")]
    public async Task DivisionThatIsNotOneOfThatCountry_IsNotFound(string route)
    {
        // No such code; a division of another country; the code of a locality, which is not a division.
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo("geo.division.not_found");
    }

    [Test]
    [Arguments("v1/divisions/AR-14")]
    [Arguments("v1/divisions")]
    public async Task Division_IsNotServedOutsideItsCountry(string route)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("cordoba")]
    [Arguments("CÓRDOBA")]
    [Arguments("  Córdo ")]
    public async Task Search_IgnoresAccentsAndCapitals(string text)
    {
        var lines = await ArgentinaFile.DivisionsAsync();
        var expected = lines.Count(line =>
            line.Name.Replace('ó', 'o').Contains(Typed(text), StringComparison.OrdinalIgnoreCase)
        );

        var page = await GetAsync($"v1/countries/AR/divisions?pageSize=100&search={Uri.EscapeDataString(text)}");

        await Assert.That(expected).IsGreaterThan(1);
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(expected);
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).Contains("AR-14");
    }

    [Test]
    public async Task List_IsNarrowedByLevelAndParent_AndCountsWhatItShows()
    {
        var lines = await ArgentinaFile.DivisionsAsync();
        var departments = lines
            .Where(line =>
                string.Equals(line.Kind, "department", StringComparison.Ordinal)
                && string.Equals(line.Parent, "AR-14", StringComparison.Ordinal)
            )
            .Select(line => line.Code)
            .ToArray();

        var page = await GetAsync("v1/countries/AR/divisions?kind=department&parent=ar-14&pageSize=100");

        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(departments.Length);
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).IsEquivalentTo(departments);

        // Each one says what holds it by name, so a list is shown without asking for anything else.
        string[] parents =
        [
            .. page.GetProperty("items")
                .EnumerateArray()
                .Select(item => item.GetProperty("parent"))
                .Select(CountryRouteTests.Named),
        ];
        string[] chains =
        [
            .. page.GetProperty("items")
                .EnumerateArray()
                .Select(item => string.Join(" > ", CountryRouteTests.Chain(item))),
        ];
        await Assert.That(parents.Distinct(StringComparer.Ordinal)).IsEquivalentTo(["AR-14 Córdoba (province)"]);
        await Assert.That(chains.Distinct(StringComparer.Ordinal)).IsEquivalentTo(["AR-14 Córdoba (province)"]);
    }

    [Test]
    public async Task List_WithNoFilter_HoldsEveryDivisionOfTheCountry_InNameOrder()
    {
        var lines = await ArgentinaFile.DivisionsAsync();

        var first = await GetAsync("v1/countries/AR/divisions?kind=province&page=1&pageSize=20");
        var second = await GetAsync("v1/countries/AR/divisions?kind=province&page=2&pageSize=20");
        var everything = await GetAsync("v1/countries/AR/divisions?pageSize=1");

        string[] names =
        [
            .. CountryRouteTests.Strings(first.GetProperty("items"), "name"),
            .. CountryRouteTests.Strings(second.GetProperty("items"), "name"),
        ];
        await Assert.That(names.Length).IsEqualTo(24);
        await Assert.That(names[0]).IsEqualTo("Buenos Aires");
        await Assert.That(names[^1]).IsEqualTo("Tucumán");
        await Assert.That(names.Distinct(StringComparer.Ordinal).Count()).IsEqualTo(24);
        await Assert.That(everything.GetProperty("total").GetInt64()).IsEqualTo(lines.Count);
    }

    [Test]
    [Arguments("pageSize=101")]
    [Arguments("page=0")]
    public async Task List_RefusesAPageOutOfBounds(string paging)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri($"v1/countries/AR/divisions?{paging}", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    [Arguments("v1/countries/AR/divisions?search=abc%00def", "search")]
    [Arguments("v1/countries/AR/divisions?kind=%00", "kind")]
    [Arguments("v1/countries/AR/divisions?parent=AR-14%00", "parent")]
    [Arguments("v1/countries/AR/divisions?search=a%EF%BF%BEb", "search")]
    public async Task TextThatNamesNothing_IsRefused_AndNamed(string route, string field)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem.GetRawText()).Contains(field);
        await Assert.That(problem.GetRawText()).Contains("geo.query.text_invalid");
    }

    [Test]
    public async Task Search_LongerThanAnyName_IsRefused()
    {
        using var client = app.Http();

        using var response = await client.GetAsync(
            new Uri($"v1/countries/AR/divisions?search={new string('a', 201)}", UriKind.Relative)
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task List_OfALevelWrittenInCapitals_IsTheSameLevel()
    {
        var page = await GetAsync("v1/countries/AR/divisions?kind=PROVINCE");

        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(24);
    }

    [Test]
    [Arguments("kind=canton", "geo.division_kind.not_found", "'kind'")]
    [Arguments("kind=locality", "geo.division_kind.not_found", "'kind'")]
    [Arguments("parent=AR-99", "geo.division.not_found", "'parent'")]
    [Arguments("kind=department&parent=AR-14014010", "geo.division.not_found", "'parent'")]
    public async Task List_NarrowedByWhatTheCountryDoesNotHave_IsNotFound_AndSaysWhichOne(
        string filter,
        string code,
        string named
    )
    {
        // A locality is not a level, nor a division: its country lists it apart.
        using var client = app.Http();
        using var response = await client.GetAsync(new Uri($"v1/countries/AR/divisions?{filter}", UriKind.Relative));

        var problem = await response.Content.ReadAsStringAsync();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem).Contains(code);
        await Assert.That(problem).Contains(named);
    }

    [Test]
    public async Task List_OfALevelWithNothingUnderThatParent_IsAnEmptyList_NotAnError()
    {
        // Both exist: a department has no provinces below it.
        var page = await GetAsync("v1/countries/AR/divisions?kind=province&parent=AR-14014");

        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(0);
    }

    /// <summary>What the person meant, written here by hand so the test does not lean on the code it tests.</summary>
    private static string Typed(string text) => text.Trim().ToUpperInvariant().Replace('Ó', 'O');

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
