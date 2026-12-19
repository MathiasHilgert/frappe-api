using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The cities and towns of a country, read under it by code, or listed, narrowed and paged.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class LocalityRouteTests(GeoApp app)
{
    [Test]
    public async Task Locality_IsInADivision_NamesItsGovernment_AndInheritsItsTimeZone()
    {
        var locality = await GetAsync("v1/countries/ar/localities/ar-14014010");

        await Assert.That(locality.GetProperty("code").GetString()).IsEqualTo("AR-14014010");
        await Assert.That(locality.GetProperty("name").GetString()).IsEqualTo("Córdoba");
        await Assert.That(locality.GetProperty("country").GetString()).IsEqualTo("AR");
        await Assert
            .That(CountryRouteTests.Named(locality.GetProperty("division")))
            .IsEqualTo("AR-14014 Capital (department)");
        await Assert
            .That(CountryRouteTests.Chain(locality))
            .IsEquivalentTo(["AR-14014 Capital (department)", "AR-14 Córdoba (province)"], CollectionOrdering.Matching);
        await Assert
            .That(CountryRouteTests.Named(locality.GetProperty("government")))
            .IsEqualTo("AR-140077 Córdoba (municipality)");
        await Assert.That(locality.GetProperty("partOf").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(locality.GetProperty("timeZone").GetString()).IsEqualTo("America/Argentina/Cordoba");
        await Assert.That(locality.GetProperty("isRetired").GetBoolean()).IsFalse();
        await Assert.That(locality.TryGetProperty("kind", out _)).IsFalse();
    }

    [Test]
    [Arguments("v1/countries/AR/localities/AR-00000000")]
    [Arguments("v1/countries/FR/localities/AR-14014010")]
    [Arguments("v1/countries/AR/localities/AR-14")]
    public async Task LocalityThatIsNotOneOfThatCountry_IsNotFound(string route)
    {
        // No such code; a locality of another country; the code of a division, which is not a locality.
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo("geo.locality.not_found");
    }

    [Test]
    [Arguments("cordoba")]
    [Arguments("CÓRDOBA")]
    [Arguments("  Córdo ")]
    public async Task Search_IgnoresAccentsAndCapitals(string text)
    {
        var lines = await ArgentinaFile.LocalitiesAsync();
        var expected = lines.Count(line =>
            line.Name.Replace('ó', 'o').Contains(Typed(text), StringComparison.OrdinalIgnoreCase)
        );

        var page = await GetAsync($"v1/countries/AR/localities?pageSize=100&search={Uri.EscapeDataString(text)}");

        await Assert.That(expected).IsGreaterThan(0);
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(expected);
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).Contains("AR-14014010");
    }

    [Test]
    public async Task List_OfAProvince_HoldsTheLocalitiesOfEveryDivisionBelowIt()
    {
        var divisions = await ArgentinaFile.DivisionsAsync();
        var localities = await ArgentinaFile.LocalitiesAsync();
        var below = divisions
            .Where(line => string.Equals(line.Parent, "AR-94", StringComparison.Ordinal))
            .Select(line => line.Code)
            .ToHashSet(StringComparer.Ordinal);
        var expected = localities
            .Where(line =>
                below.Contains(line.Division) || (line.Government is not null && below.Contains(line.Government))
            )
            .Select(line => line.Code)
            .ToArray();

        var page = await GetAsync("v1/countries/AR/localities?division=ar-94&pageSize=100");

        await Assert.That(expected.Length).IsGreaterThan(3);
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(expected.Length);
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).IsEquivalentTo(expected);
    }

    [Test]
    public async Task List_OfADepartment_HoldsTheLocalitiesInIt()
    {
        var localities = await ArgentinaFile.LocalitiesAsync();
        var expected = localities
            .Where(line => string.Equals(line.Division, "AR-14014", StringComparison.Ordinal))
            .Select(line => line.Code)
            .ToArray();

        var page = await GetAsync("v1/countries/AR/localities?division=AR-14014&pageSize=100");

        await Assert.That(expected).Contains("AR-14014010");
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).IsEquivalentTo(expected);

        // Two places of one name are told apart in the list itself: the piece names its whole, and both say where
        // they are by name.
        var items = page.GetProperty("items").EnumerateArray().ToArray();
        string[] chains = [.. items.Select(item => string.Join(" > ", CountryRouteTests.Chain(item)))];
        var piece = items.Single(item =>
            string.Equals(item.GetProperty("code").GetString(), "AR-1401401003", StringComparison.Ordinal)
        );
        var whole = items.Single(item =>
            string.Equals(item.GetProperty("code").GetString(), "AR-14014010", StringComparison.Ordinal)
        );
        await Assert
            .That(chains.Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(["AR-14014 Capital (department) > AR-14 Córdoba (province)"]);
        await Assert
            .That(CountryRouteTests.Named(piece.GetProperty("division")))
            .IsEqualTo("AR-14014 Capital (department)");
        await Assert.That(CountryRouteTests.Named(piece.GetProperty("partOf"))).IsEqualTo("AR-14014010 Córdoba");
        await Assert.That(whole.GetProperty("partOf").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(CountryRouteTests.Named(whole.GetProperty("government")))
            .IsEqualTo("AR-140077 Córdoba (municipality)");
    }

    [Test]
    public async Task List_OfAMunicipality_HoldsTheLocalitiesItGoverns_WhichNoDivisionBelowItHolds()
    {
        var localities = await ArgentinaFile.LocalitiesAsync();
        var expected = localities
            .Where(line => string.Equals(line.Government, "AR-140077", StringComparison.Ordinal))
            .Select(line => line.Code)
            .ToArray();

        var page = await GetAsync("v1/countries/AR/localities?division=AR-140077&pageSize=100");

        await Assert.That(expected).Contains("AR-14014010");
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(expected.Length);
        await Assert.That(CountryRouteTests.Strings(page.GetProperty("items"), "code")).IsEquivalentTo(expected);
    }

    [Test]
    [Arguments("AR-00")]
    [Arguments("AR-14014010")]
    public async Task List_OfADivisionThatIsNotOne_IsNotFound_AndSaysItWasTheDivision(string division)
    {
        using var client = app.Http();
        using var response = await client.GetAsync(
            new Uri($"v1/countries/AR/localities?division={division}", UriKind.Relative)
        );

        var problem = await response.Content.ReadAsStringAsync();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem).Contains("geo.division.not_found");
        await Assert.That(problem).Contains("'division'");
        await Assert.That(problem).DoesNotContain(division);
    }

    [Test]
    public async Task Search_ThatMatchesNothing_IsAnEmptyList_NotAnError()
    {
        var page = await GetAsync("v1/countries/AR/localities?division=AR-14&search=zzzzzz");

        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(0);
    }

    [Test]
    public async Task List_WithNoFilter_HoldsEveryLocalityOfTheCountry_InNameOrder_AndNarrowsByBoth()
    {
        var lines = await ArgentinaFile.LocalitiesAsync();

        var everything = await GetAsync("v1/countries/AR/localities?pageSize=3");
        var both = await GetAsync("v1/countries/AR/localities?division=AR-82&search=rosario");

        string[] names = [.. CountryRouteTests.Strings(everything.GetProperty("items"), "name")];
        await Assert.That(everything.GetProperty("total").GetInt64()).IsEqualTo(lines.Count);
        await Assert.That(names).IsEquivalentTo(names.Order(StringComparer.Ordinal), CollectionOrdering.Matching);
        await Assert.That(CountryRouteTests.Strings(both.GetProperty("items"), "code")).Contains("AR-82084270");
        await Assert
            .That(
                CountryRouteTests
                    .Strings(both.GetProperty("items"), "code")
                    .All(code => code.StartsWith("AR-82", StringComparison.Ordinal))
            )
            .IsTrue();
    }

    [Test]
    [Arguments("v1/countries/AR/localities?pageSize=101", "pageSize")]
    [Arguments("v1/countries/AR/localities?page=0", "page")]
    [Arguments("v1/countries/AR/localities?search=abc%00def", "search")]
    [Arguments("v1/countries/AR/localities?division=AR-14%00", "division")]
    public async Task ListThatAsksForWhatCannotBe_IsRefused_AndNamed(string route, string field)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem.GetRawText()).Contains(field);
    }

    /// <summary>What the person meant, written here by hand so the test does not lean on the code it tests.</summary>
    private static string Typed(string text) => text.Trim().ToUpperInvariant().Replace('Ó', 'O');

    private async Task<JsonElement> GetAsync(string route)
    {
        using var client = app.Http();
        return await client.GetFromJsonAsync<JsonElement>(new Uri(route, UriKind.Relative));
    }
}
