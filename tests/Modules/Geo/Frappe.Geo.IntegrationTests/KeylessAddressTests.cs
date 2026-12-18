using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

[ClassDataSource<KeylessApp>(Shared = SharedType.PerClass)]
public sealed class KeylessAddressTests(KeylessApp app)
{
    [Test]
    public async Task ProviderWithNoKey_IsSkipped_NotCalled_AndNotCounted()
    {
        using var client = app.Http();

        using var response = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-suggestions", UriKind.Relative),
            new { text = "Av Corrientes 1234" }
        );

        var suggested = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(suggested.GetProperty("suggestions")[0].GetProperty("id").GetString()!).StartsWith("georef:");
        await Assert.That(app.AddressProviders.Calls.Any(call => call.IsTo("google.test"))).IsFalse();
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.address_usage WHERE provider = 'google'")
            )
            .IsEqualTo(0);
    }

    [Test]
    [DependsOn(nameof(ProviderWithNoKey_IsSkipped_NotCalled_AndNotCounted))]
    public async Task OneOrigin_IsLimitedAcrossTheTwoRoutes_AndARefusedRequestCallsNoProvider()
    {
        using var client = app.Http();
        var body = new { text = "Av Corrientes 1234" };
        using var second = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-resolutions", UriKind.Relative),
            new { suggestion = "georef:unreadable" }
        );
        using var third = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-suggestions", UriKind.Relative),
            body
        );
        var calls = app.AddressProviders.Calls.Count;

        using var fourth = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-suggestions", UriKind.Relative),
            body
        );

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(fourth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(fourth.Headers.RetryAfter).IsNotNull();
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(calls);
    }
}
