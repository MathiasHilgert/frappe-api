using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The currencies and the languages of the platform: two small catalogues anyone reads.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class CurrencyAndLanguageRouteTests(GeoApp app)
{
    [Test]
    public async Task Currencies_AreListedByName_InTheLanguageOfTheRequest_WithTheirDecimals()
    {
        var page = await GetAsync("v1/currencies", "es");

        await Assert
            .That(CountryRouteTests.Strings(page.GetProperty("items"), "name"))
            .IsEquivalentTo(
                ["Dólar estadounidense", "Euro", "Peso argentino", "Real brasileño"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(CountryRouteTests.Strings(page.GetProperty("items"), "code"))
            .IsEquivalentTo(["USD", "EUR", "ARS", "BRL"], CollectionOrdering.Matching);
        await Assert.That(page.GetProperty("items")[0].GetProperty("decimals").GetInt32()).IsEqualTo(2);
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(4);
    }

    [Test]
    public async Task Currencies_ArePaged()
    {
        var page = await GetAsync("v1/currencies?page=2&pageSize=3", "en");

        await Assert.That(page.GetProperty("items").GetArrayLength()).IsEqualTo(1);
        await Assert.That(page.GetProperty("items")[0].GetProperty("code").GetString()).IsEqualTo("USD");
        await Assert.That(page.GetProperty("total").GetInt64()).IsEqualTo(4);
    }

    [Test]
    public async Task Languages_AreTheGeneralOnesAndTwoVariants_TiedToNoCountry()
    {
        var page = await GetAsync("v1/languages?pageSize=100", "en");

        await Assert
            .That(CountryRouteTests.Strings(page.GetProperty("items"), "tag"))
            .IsEquivalentTo(["de", "en", "es", "es-AR", "fr", "it", "pt", "pt-BR"]);
        var german = page.GetProperty("items")
            .EnumerateArray()
            .Single(item => string.Equals(item.GetProperty("tag").GetString(), "de", StringComparison.Ordinal));
        await Assert.That(german.GetProperty("name").GetString()).IsEqualTo("German");
        await Assert.That(german.GetProperty("ownName").GetString()).IsEqualTo("Deutsch");
        await Assert.That(german.GetProperty("direction").GetString()).IsEqualTo("ltr");
    }

    private async Task<JsonElement> GetAsync(string route, string language)
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative));
        request.Headers.Add("Accept-Language", language);
        using var response = await client.SendAsync(request);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
