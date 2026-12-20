using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Currencies;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Languages;
using Frappe.Platform.Domain;

namespace Frappe.Geo.UnitTests.Catalogue;

/// <summary>Every entry of the catalogue is listed, described again by its file, or retired; never deleted.</summary>
public sealed class CatalogueEntryTests
{
    private static readonly CountryCode Argentina = new("AR");

    [Test]
    public async Task Country_IsRetired_AndComesBackWithWhatItsFileSays()
    {
        var country = Country.List(Argentina, Text("Argentina"));
        await Assert.That(country.IsRetired).IsFalse();
        await Assert.That(country.Name).IsEqualTo(Text("Argentina"));

        country.Retire();
        await Assert.That(country.IsRetired).IsTrue();

        country.Describe(Text("República Argentina"));
        await Assert.That(country.IsRetired).IsFalse();
        await Assert.That(country.Name).IsEqualTo(Text("República Argentina"));
    }

    [Test]
    public async Task DivisionKind_IsRetired_AndComesBackAtTheLevelItsFileSays()
    {
        var kind = DivisionKind.List(Argentina, "province", Text("Province"), 1);
        await Assert.That(kind.IsRetired).IsFalse();
        await Assert.That(kind.Country).IsEqualTo(Argentina);
        await Assert.That(kind.Code).IsEqualTo("province");
        await Assert.That(kind.Level).IsEqualTo(1);

        kind.Retire();
        await Assert.That(kind.IsRetired).IsTrue();

        kind.Describe(Text("State"), 2);
        await Assert.That(kind.IsRetired).IsFalse();
        await Assert.That(kind.Name).IsEqualTo(Text("State"));
        await Assert.That(kind.Level).IsEqualTo(2);
    }

    [Test]
    public async Task Currency_IsRetired_AndComesBackWithItsDecimals()
    {
        var currency = Currency.List(new CurrencyCode("ARS"), Text("Peso"), 2);
        await Assert.That(currency.IsRetired).IsFalse();
        await Assert.That(currency.Decimals).IsEqualTo(2);

        currency.Retire();
        await Assert.That(currency.IsRetired).IsTrue();

        currency.Describe(Text("Argentine peso"), 0);
        await Assert.That(currency.IsRetired).IsFalse();
        await Assert.That(currency.Name).IsEqualTo(Text("Argentine peso"));
        await Assert.That(currency.Decimals).IsEqualTo(0);
    }

    [Test]
    public async Task Language_IsRetired_AndComesBackWithItsOwnNameAndDirection()
    {
        var language = Language.List(new LanguageTag("es"), Text("Spanish"), "español", TextDirection.LeftToRight);
        await Assert.That(language.IsRetired).IsFalse();
        await Assert.That(language.OwnName).IsEqualTo("español");

        language.Retire();
        await Assert.That(language.IsRetired).IsTrue();

        language.Describe(Text("Arabic"), "العربية", TextDirection.RightToLeft);
        await Assert.That(language.IsRetired).IsFalse();
        await Assert.That(language.Name).IsEqualTo(Text("Arabic"));
        await Assert.That(language.OwnName).IsEqualTo("العربية");
        await Assert.That(language.Direction).IsEqualTo(TextDirection.RightToLeft);
    }

    [Test]
    public async Task CountryLinks_SayWhichOneIsTheDefault()
    {
        var zone = CountryTimeZone.List(Argentina, "America/Argentina/Cordoba", isDefault: true);
        var currency = CountryCurrency.List(Argentina, new CurrencyCode("USD"), isDefault: true);
        await Assert.That(zone.Country).IsEqualTo(Argentina);
        await Assert.That(zone.Zone).IsEqualTo("America/Argentina/Cordoba");
        await Assert.That(zone.IsDefault).IsTrue();
        await Assert.That(currency.Country).IsEqualTo(Argentina);
        await Assert.That(currency.Currency).IsEqualTo(new CurrencyCode("USD"));
        await Assert.That(currency.IsDefault).IsTrue();

        zone.Describe(isDefault: false);
        currency.Describe(isDefault: false);

        await Assert.That(zone.IsDefault).IsFalse();
        await Assert.That(currency.IsDefault).IsFalse();
    }

    [Test]
    public async Task Division_IsRetired()
    {
        var division = Division.List(
            new("AR-14"),
            Argentina,
            new("province", "Córdoba", null, "America/Argentina/Cordoba")
        );

        division.Retire();

        await Assert.That(division.IsRetired).IsTrue();
    }

    private static LocalizedText Text(string english) =>
        LocalizedText.Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = english }).Value;
}
