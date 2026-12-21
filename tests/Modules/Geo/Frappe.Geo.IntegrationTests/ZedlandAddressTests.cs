using System.Text.Json;
using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Application.Ports;

namespace Frappe.Geo.IntegrationTests;

/// <summary>Addresses of a country that arrived as files, which names a provider that knows another country alone.</summary>
[ClassDataSource<ZedlandApp>(Shared = SharedType.PerClass)]
[NotInParallel(GeoApp.Addresses)]
public sealed class ZedlandAddressTests(ZedlandApp app)
{
    [Test]
    public async Task ProviderOfOneCountry_NamedByAnother_IsOutOfReach_AndIsNotAsked()
    {
        app.AddressProviders.Reset();
        using var client = app.Http();
        using var response = await client.PostAsJsonAsync(
            new Uri("v1/countries/ZZ/address-suggestions", UriKind.Relative),
            new { text = "Av Corrientes 1234" }
        );

        var suggested = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(suggested.GetProperty("suggestions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(suggested.GetProperty("reason").GetString()).IsEqualTo("providerUnavailable");
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("Harbor", "North", "ZZ-HARBOR-TOWN")]
    [Arguments("harbor", null, "ZZ-HARBOR-TOWN")]
    [Arguments("Twin", "North", null)]
    [Arguments("Twin", null, null)]
    [Arguments("Harbor", "South", null)]
    public async Task NameOfAPlace_IsTheOneWholeLocalityOfThatName_WhateverItsCodeLooksLike(
        string name,
        string? region,
        string? expected
    )
    {
        LocalitySummary? found = null;
        await app.ClientFor(await app.NewTenantAsync())
            .RunAsync<GetCountry, IQueryHandler<GetCountry, Result<CountryDetails>>, Result>(
                async (services, token) =>
                {
                    var localities = services.GetRequiredService<IAddressLocalities>();
                    found = await localities.FindAsync(new("ZZ"), code: null, name, region, token);
                    return Result.Success;
                }
            );

        await Assert.That(found?.Code).IsEqualTo(expected);
    }
}
