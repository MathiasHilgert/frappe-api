using Frappe.Businesses.Application.Mails;

namespace Frappe.Businesses.UnitTests.Mails;

public sealed class UnlinkedTests
{
    [Test]
    [Arguments("La Esquina", "La Esquina")]
    [Arguments("Sr. Pérez", "Sr. Pérez")]
    [Arguments("La Esquina S.A.", "La Esquina S.|A.")]
    [Arguments("https://gana.com/ya", "https:|/|/|gana.|com/|ya")]
    [Arguments("ana@gana.com", "ana@|gana.|com")]
    public async Task Name_IsReadTheSame_AndNoPartOfItIsAnAddress(string name, string written) =>
        await Assert.That(Unlinked.Of(name).Replace('\u200B', '|')).IsEqualTo(written);
}
