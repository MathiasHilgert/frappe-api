using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using TUnit.Assertions.Enums;

namespace Frappe.Geo.UnitTests.Countries;

public sealed class GetCountryHandlerTests
{
    private static readonly CountryProfile Zedland = new(
        "ZZ",
        Text("Zedland", "Zedlandia"),
        IsRetired: false,
        [
            new("USD", Text("US dollar", "Dólar"), 2, IsDefault: false),
            new("ZZD", Text("Zed", "Zed"), 0, IsDefault: true),
            new("EUR", Text("Euro", "Euro"), 2, IsDefault: false),
        ],
        [new("Etc/UTC", IsDefault: false), new("Etc/GMT+3", IsDefault: true)],
        [new("town", Text("Town", "Pueblo"), 2), new("region", Text("Region", "Región"), 1)]
    );

    [Test]
    public async Task Country_ListsItsDefaultsFirst_ItsLevelsFromTheWidest_InTheLanguageOfTheWork()
    {
        var handler = new GetCountryHandler(new Profiles(Zedland), new Speaking("es"));

        var country = (await handler.Handle(new(new("ZZ")), CancellationToken.None)).Value;

        await Assert.That(country.Name).IsEqualTo("Zedlandia");
        await Assert
            .That(country.Currencies.Select(currency => currency.Code))
            .IsEquivalentTo(["ZZD", "EUR", "USD"], CollectionOrdering.Matching);
        await Assert.That(country.Currencies[1].Name).IsEqualTo("Euro");
        await Assert
            .That(country.TimeZones.Select(zone => zone.Id))
            .IsEquivalentTo(["Etc/GMT+3", "Etc/UTC"], CollectionOrdering.Matching);
        await Assert
            .That(country.DivisionKinds.Select(level => level.Name))
            .IsEquivalentTo(["Región", "Pueblo"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CountryNobodyListed_IsNotFound()
    {
        var handler = new GetCountryHandler(new Profiles(Zedland), new Speaking("en"));

        var result = await handler.Handle(new(new("FR")), CancellationToken.None);

        await Assert.That(result.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(result.Error.Kind).IsEqualTo(ErrorKind.NotFound);
    }

    private static LocalizedText Text(string english, string spanish) =>
        LocalizedText
            .Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = english, ["es"] = spanish })
            .Value;

    private sealed class Profiles(params CountryProfile[] countries) : IGetCountryQueryService
    {
        public Task<CountryProfile?> GetAsync(CountryCode code, CancellationToken cancellationToken) =>
            Task.FromResult(
                countries.FirstOrDefault(country => string.Equals(country.Code, code.Value, StringComparison.Ordinal))
            );
    }

    private sealed class Speaking(string tag) : ICurrentLocale
    {
        public Locale Locale { get; } = Locale.Create(tag).Value;
    }
}
