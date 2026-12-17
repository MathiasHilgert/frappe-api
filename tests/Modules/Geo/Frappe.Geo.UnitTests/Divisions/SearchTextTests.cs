using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.UnitTests.Divisions;

public sealed class SearchTextTests
{
    [Test]
    [Arguments("Córdoba", "cordoba")]
    [Arguments("  ÑANDÚ  ", "nandu")]
    [Arguments("Güemes", "guemes")]
    [Arguments("São João", "sao joao")]
    [Arguments("9 de Julio", "9 de julio")]
    [Arguments("", "")]
    public async Task Fold_DropsAccentsCapitalsAndTheSpacesAround(string name, string folded) =>
        await Assert.That(SearchText.Fold(name)).IsEqualTo(folded);

    [Test]
    public async Task Fold_IsTheSame_HoweverTheAccentWasTyped() =>
        await Assert.That(SearchText.Fold("Co\u0301rdoba")).IsEqualTo(SearchText.Fold("C\u00F3rdoba"));
}
