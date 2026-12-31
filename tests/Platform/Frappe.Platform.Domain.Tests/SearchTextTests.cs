namespace Frappe.Platform.Domain.Tests;

public sealed class SearchTextTests
{
    [Test]
    [Arguments("Córdoba", "cordoba")]
    [Arguments("  ÑANDÚ  ", "nandu")]
    [Arguments("Güemes", "guemes")]
    [Arguments("São João", "sao joao")]
    [Arguments("9 de Julio", "9 de julio")]
    [Arguments("ΟΔΟΣ", "οδοσ")]
    [Arguments("οδός", "οδοσ")]
    [Arguments("Straße", "strasse")]
    [Arguments("STRASSE", "strasse")]
    [Arguments("STRAẞE", "strasse")]
    [Arguments("КУХНЯ", "кухня")]
    [Arguments("", "")]
    public async Task Fold_DropsAccentsCapitalsAndTheSpacesAround(string name, string folded) =>
        await Assert.That(SearchText.Fold(name)).IsEqualTo(folded);

    [Test]
    public async Task Fold_IsTheSame_HoweverTheAccentWasTyped() =>
        await Assert.That(SearchText.Fold("Co\u0301rdoba")).IsEqualTo(SearchText.Fold("C\u00F3rdoba"));
}
