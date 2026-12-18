using System.Net;

namespace Frappe.Geo.IntegrationTests;

[ClassDataSource<PatientApp>(Shared = SharedType.PerClass)]
[NotInParallel(GeoApp.Addresses)]
public sealed class PatientAddressTests(PatientApp app)
{
    [Test]
    public async Task ProviderThatFails_IsCalledOnce_SoTheCountOfTheDayIsTheCallsThatLeft()
    {
        app.AddressProviders.Reset();
        app.AddressProviders.GoogleIsDown = true;
        app.AddressProviders.GeorefIsDown = true;
        using var client = app.Http();

        using var response = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-suggestions", UriKind.Relative),
            new { text = "Av Corrientes 1234" }
        );

        // Nothing asks a provider again on its own: the next provider is the second try. So a call counted is one
        // call that left, and the cap of the day is the most a provider is ever asked.
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(app.AddressProviders.Calls.Count(call => call.IsTo("google.test"))).IsEqualTo(1);
        await Assert.That(app.AddressProviders.Calls.Count(call => call.IsTo("georef.test"))).IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT coalesce(sum(count), 0) FROM geo.address_usage WHERE day = current_date"
                )
            )
            .IsEqualTo(2);
    }
}
