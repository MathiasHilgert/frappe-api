using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.UnitTests.Divisions;

public sealed class DivisionTests
{
    private static readonly DivisionPlace Cordoba = new("province", "Córdoba", null, "America/Argentina/Cordoba");

    [Test]
    public async Task Division_KeepsItsNameAsPeopleLookForIt()
    {
        var division = Division.List(new("AR-14"), new CountryCode("AR"), Cordoba);

        await Assert.That(division.Name).IsEqualTo("Córdoba");
        await Assert.That(division.SearchName).IsEqualTo("cordoba");
        await Assert.That(division.IsRetired).IsFalse();
    }

    [Test]
    public async Task DivisionThatComesBackToItsFile_IsNoLongerRetired_AndTakesWhatTheFileSays()
    {
        var division = Division.List(new("AR-14"), new CountryCode("AR"), Cordoba);
        division.Retire();

        division.Describe(Cordoba with { Name = "Nueva Córdoba", Parent = new DivisionCode("AR-1") });

        await Assert.That(division.IsRetired).IsFalse();
        await Assert.That(division.SearchName).IsEqualTo("nueva cordoba");
        await Assert.That(division.Parent).IsEqualTo(new DivisionCode("AR-1"));
    }

    [Test]
    [Arguments(" ar-14 ", "AR-14")]
    [Arguments("AR-14", "AR-14")]
    public async Task Code_IsRead_HoweverItIsWritten(string written, string code) =>
        await Assert.That(DivisionCode.From(written)).IsEqualTo(new DivisionCode(code));
}
