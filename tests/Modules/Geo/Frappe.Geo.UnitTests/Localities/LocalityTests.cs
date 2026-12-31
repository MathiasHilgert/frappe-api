using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.UnitTests.Localities;

public sealed class LocalityTests
{
    private static readonly LocalityPlace Cordoba = new(
        "Córdoba",
        new DivisionCode("AR-14014"),
        new DivisionCode("AR-140077"),
        "America/Argentina/Cordoba",
        PartOf: null,
        new MapPoint(-31.41, -64.19)
    );

    [Test]
    public async Task Locality_KeepsItsNameAsPeopleLookForIt_AndTheDivisionsItNames()
    {
        var locality = Locality.List(new("AR-14014010"), new CountryCode("AR"), Cordoba);

        await Assert.That(locality.Name).IsEqualTo("Córdoba");
        await Assert.That(locality.SearchName).IsEqualTo("cordoba");
        await Assert.That(locality.Country).IsEqualTo(new CountryCode("AR"));
        await Assert.That(locality.Division).IsEqualTo(new DivisionCode("AR-14014"));
        await Assert.That(locality.Government).IsEqualTo(new DivisionCode("AR-140077"));
        await Assert.That(locality.TimeZone).IsEqualTo("America/Argentina/Cordoba");
        await Assert.That(locality.PartOf).IsNull();
        await Assert.That(locality.Centre).IsEqualTo(new MapPoint(-31.41, -64.19));
        await Assert.That(locality.IsRetired).IsFalse();
    }

    [Test]
    public async Task LocalityThatComesBackToItsFile_IsNoLongerRetired_AndTakesWhatTheFileSays()
    {
        var locality = Locality.List(new("AR-14014010"), new CountryCode("AR"), Cordoba);

        locality.Retire();
        await Assert.That(locality.IsRetired).IsTrue();
        locality.Describe(
            new(
                "Nueva Córdoba",
                new DivisionCode("AR-14021"),
                Government: null,
                "Etc/UTC",
                new("AR-14014010"),
                Centre: null
            )
        );

        await Assert.That(locality.IsRetired).IsFalse();
        await Assert.That(locality.Name).IsEqualTo("Nueva Córdoba");
        await Assert.That(locality.SearchName).IsEqualTo("nueva cordoba");
        await Assert.That(locality.Division).IsEqualTo(new DivisionCode("AR-14021"));
        await Assert.That(locality.Government).IsNull();
        await Assert.That(locality.TimeZone).IsEqualTo("Etc/UTC");
        await Assert.That(locality.Centre).IsNull();
        await Assert.That(locality.PartOf).IsEqualTo(new LocalityCode("AR-14014010"));
    }

    [Test]
    [Arguments(" ar-14014010 ", "AR-14014010")]
    [Arguments("AR-14014010", "AR-14014010")]
    public async Task Code_IsRead_HoweverItIsWritten(string written, string code) =>
        await Assert.That(LocalityCode.From(written)).IsEqualTo(new LocalityCode(code));

    [Test]
    public async Task LocalityNobodyListed_IsNotFound_AndTheErrorDoesNotRepeatTheCode()
    {
        var error = LocalityErrors.NotFound(new("AR-0"));

        await Assert.That(error.Code).IsEqualTo("geo.locality.not_found");
        await Assert.That(error.Message).DoesNotContain("AR-0");
    }
}
