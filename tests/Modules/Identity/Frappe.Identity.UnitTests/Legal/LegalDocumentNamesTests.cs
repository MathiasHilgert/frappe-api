using Frappe.Identity.Application.Legal;
using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.UnitTests.Legal;

/// <summary>The name other modules and the address of a document give it: the two are one.</summary>
public sealed class LegalDocumentNamesTests
{
    [Test]
    public async Task EveryDocument_HasTheNameItIsFoundBy()
    {
        foreach (var kind in Enum.GetValues<LegalDocumentKind>())
            await Assert.That(LegalDocumentNames.Find(LegalDocumentNames.Of(kind))).IsEqualTo(kind);

        await Assert.That(LegalDocumentNames.Of(LegalDocumentKind.Terms)).IsEqualTo("terms");
        await Assert.That(() => LegalDocumentNames.Of((LegalDocumentKind)99)).Throws<ArgumentOutOfRangeException>();
    }
}
