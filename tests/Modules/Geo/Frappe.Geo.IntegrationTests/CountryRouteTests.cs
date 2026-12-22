using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>Anyone reads the countries, with no session and in the language of the request.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class CountryRouteTests(GeoApp app)
{
    [Test]
    public async Task Country_BringsItsCurrenciesTimeZonesAndLevels_TheDefaultFirst()
    {
        using var client = app.Http();

        var country = await client.GetFromJsonAsync<JsonElement>(new Uri("v1/countries/AR", UriKind.Relative));

        await Assert.That(country.GetProperty("code").GetString()).IsEqualTo("AR");
        await Assert.That(country.GetProperty("isRetired").GetBoolean()).IsFalse();
        await Assert
            .That(Strings(country.GetProperty("currencies"), "code"))
            .IsEquivalentTo(["ARS", "BRL", "EUR", "USD"], CollectionOrdering.Matching);
        await Assert.That(country.GetProperty("currencies")[0].GetProperty("isDefault").GetBoolean()).IsTrue();
        await Assert.That(country.GetProperty("currencies")[0].GetProperty("decimals").GetInt32()).IsEqualTo(2);
        await Assert.That(country.GetProperty("timeZones").GetArrayLength()).IsEqualTo(12);
        await Assert
            .That(country.GetProperty("timeZones")[0].GetProperty("id").GetString())
            .IsEqualTo("America/Argentina/Buenos_Aires");
        await Assert.That(country.GetProperty("timeZones")[0].GetProperty("isDefault").GetBoolean()).IsTrue();
        await Assert
            .That(Strings(country.GetProperty("divisionKinds"), "code"))
            .IsEquivalentTo(["province", "department", "municipality"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("es-AR", "Argentina", "Provincia")]
    [Arguments("en", "Argentina", "Province")]
    public async Task Country_IsNamedInTheLanguageOfTheRequest(string accepted, string name, string level)
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("v1/countries/AR", UriKind.Relative));
        request.Headers.Add("Accept-Language", accepted);

        using var response = await client.SendAsync(request);

        var country = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(country.GetProperty("name").GetString()).IsEqualTo(name);
        await Assert.That(country.GetProperty("divisionKinds")[0].GetProperty("name").GetString()).IsEqualTo(level);
    }

    [Test]
    [Arguments("pt-BR", "en", "Province")]
    [Arguments("de", "en", "Province")]
    [Arguments("es-AR", "es-AR", "Provincia")]
    [Arguments("es-CO", "es", "Provincia")]
    public async Task LanguageTheNamesAreNotWrittenIn_GetsThemInTheDefaultOne_AndTheAnswerSaysWhichItIs(
        string accepted,
        string answered,
        string level
    )
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("v1/countries/AR", UriKind.Relative));
        request.Headers.Add("Accept-Language", accepted);

        using var response = await client.SendAsync(request);

        // A language of the catalogue is not a language its names are written in: nobody is told Portuguese and
        // given English.
        var country = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([answered]);
        await Assert.That(country.GetProperty("divisionKinds")[0].GetProperty("name").GetString()).IsEqualTo(level);
    }

    [Test]
    public async Task Country_IsFound_HoweverItsCodeIsWritten_AndBySomeoneOfABusiness()
    {
        var tenant = await app.NewTenantAsync();
        using var pinned = app.Http(new TestSession { Pinned = tenant });

        var country = await pinned.GetFromJsonAsync<JsonElement>(new Uri("v1/countries/ar", UriKind.Relative));

        await Assert.That(country.GetProperty("code").GetString()).IsEqualTo("AR");
    }

    [Test]
    [Arguments("v1/countries/FR")]
    [Arguments("v1/countries/argentina")]
    [Arguments("v1/countries/FR/divisions")]
    [Arguments("v1/countries/FR/localities")]
    public async Task CountryThePlatformDoesNotWorkIn_IsNotFound(string route)
    {
        using var client = app.Http();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo("geo.country.not_found");
    }

    [Test]
    public async Task Countries_ListArgentina()
    {
        using var client = app.Http();

        var page = await client.GetFromJsonAsync<JsonElement>(new Uri("v1/countries?pageSize=100", UriKind.Relative));

        await Assert.That(Strings(page.GetProperty("items"), "code")).Contains("AR");
        await Assert.That(page.GetProperty("total").GetInt64()).IsGreaterThanOrEqualTo(1);
    }

    internal static string[] Strings(JsonElement items, string property) =>
        [.. items.EnumerateArray().Select(item => item.GetProperty(property).GetString()!)];

    /// <summary>What a place says of another one it names: its code, its name and, for a division, its level.</summary>
    internal static string Named(JsonElement place) =>
        place.TryGetProperty("kind", out var kind)
            ? $"{place.GetProperty("code").GetString()} {place.GetProperty("name").GetString()} ({kind.GetProperty("code").GetString()})"
            : $"{place.GetProperty("code").GetString()} {place.GetProperty("name").GetString()}";

    /// <summary>The places that hold another one, as it lists them: the nearest first.</summary>
    internal static string[] Chain(JsonElement place) =>
        [.. place.GetProperty("within").EnumerateArray().Select(Named)];
}
