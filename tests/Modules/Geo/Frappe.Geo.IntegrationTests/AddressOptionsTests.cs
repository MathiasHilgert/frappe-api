using Frappe.Geo.Domain.Addresses;
using Frappe.Geo.Infrastructure.Addresses;
using Frappe.Geo.Infrastructure.Addresses.Georef;
using Frappe.Geo.Infrastructure.Addresses.Google;

namespace Frappe.Geo.IntegrationTests;

/// <summary>What configuration may say of a provider: a host that starts with less does not start.</summary>
public sealed class AddressOptionsTests
{
    [Test]
    [Arguments("https://places.test/", "https://geocode.test/", "AIza-key_1", true)]
    [Arguments("https://places.test/", "https://geocode.test/", null, true)]
    [Arguments("http://places.test/", "https://geocode.test/", "AIza-key_1", false)]
    [Arguments("https://places.test/", "http://geocode.test/", "AIza-key_1", false)]
    [Arguments("https://places.test/", "https://geocode.test/", "AIza-key_1\n", false)]
    [Arguments("https://places.test/", "https://geocode.test/", "AIza key", false)]
    public async Task Google_IsReachedOverTlsOnly_WithAKeyThatFitsAHeader(
        string places,
        string geocoding,
        string? key,
        bool isValid
    )
    {
        GoogleAddressesOptions options = new()
        {
            BaseAddress = new Uri(places),
            GeocodingAddress = new Uri(geocoding),
            ApiKey = key,
        };

        var result = new GoogleAddressesOptionsValidator().Validate(null, options);

        await Assert.That(result.Succeeded).IsEqualTo(isValid);
    }

    [Test]
    public async Task Georef_IsReachedOverTlsOnly_AndTheFreeCallsOfGoogleLastAMonthOf31Days()
    {
        GeorefAddressesOptions clear = new() { BaseAddress = new Uri("http://georef.test/api/") };

        await Assert.That(new GeorefAddressesOptionsValidator().Validate(null, clear).Succeeded).IsFalse();
        await Assert.That(new GoogleAddressesOptions().DailyCap * 31).IsLessThanOrEqualTo(10_000);
    }

    [Test]
    [Arguments("AR", "google", true)]
    [Arguments("ar", "google", false)]
    [Arguments("ARG", "google", false)]
    [Arguments("AR", "Google", false)]
    [Arguments("AR", "", false)]
    [Arguments("AR", "georef", false)]
    public async Task ProvidersOfACountry_AreWrittenAsTheCatalogueWritesIt_OrTheHostDoesNotStart(
        string country,
        string provider,
        bool isValid
    )
    {
        AddressOptions options = new() { Providers = { [country] = [provider, "georef"] } };

        var result = new AddressOptionsValidator().Validate(null, options);

        await Assert.That(result.Succeeded).IsEqualTo(isValid);
    }

    [Test]
    public async Task ReferenceOfGeoref_ComesBackAsItWent_AndOneTooLongToBeAskedForAgain_IsNotGiven()
    {
        var accented = new GeorefReference("AV. ÑANDÚ Y GÜEMES 1234", "82084270").ToString();
        var longest = new GeorefReference(new string('Ñ', 200), "82084270").ToString();

        await Assert
            .That(GeorefReference.Parse(accented))
            .IsEqualTo(new GeorefReference("AV. ÑANDÚ Y GÜEMES 1234", "82084270"));

        // What is given is asked for again as "georef:" and the reference: one that would not fit is never given.
        await Assert.That(SuggestionId.Create($"georef:{longest}").IsFailure).IsTrue();
        await Assert.That(GeorefReference.Parse(longest)).IsNull();
    }
}
