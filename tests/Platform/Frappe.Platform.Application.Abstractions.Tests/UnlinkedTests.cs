using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class UnlinkedTests
{
    [Test]
    [Arguments("La Esquina", "La Esquina")]
    [Arguments("Sr. Pérez", "Sr. Pérez")]
    [Arguments("La Esquina S.A.", "La Esquina S.|A.")]
    [Arguments("https://gana.com/ya", "https:|/|/|gana.|com/|ya")]
    [Arguments("ana@gana.com", "ana@|gana.|com")]
    [Arguments("gana\u3002com", "gana\u3002|com")]
    [Arguments("gana\uFF0Ecom", "gana\uFF0E|com")]
    [Arguments("gana\uFF61com", "gana\uFF61|com")]
    [Arguments("Bar 1893", "Bar 1893")]
    [Arguments("11 5555-4444", "1|1 5|5|5|5|-4|4|4|4")]
    public async Task Name_IsReadTheSame_AndNoPartOfItIsAnAddress(string name, string written) =>
        await Assert.That(Unlinked.Of(name).Replace('\u200B', '|')).IsEqualTo(written);
}
