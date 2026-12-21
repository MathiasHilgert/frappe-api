using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.UnitTests.Legal;

public sealed class DocumentVersionTests
{
    [Test]
    [Arguments("0")]
    [Arguments("2026-12")]
    [Arguments("v1.2")]
    [Arguments("abcdefghijabcdefghijabcdefghij12")]
    public async Task Version_IsLettersDigitsDotsAndHyphens(string value)
    {
        await Assert.That(DocumentVersion.Create(value).Value.Value).IsEqualTo(value);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("a b")]
    [Arguments(".")]
    [Arguments("..")]
    [Arguments("-1")]
    [Arguments("ñ")]
    [Arguments("abcdefghijabcdefghijabcdefghij123")]
    public async Task AnythingElse_IsNotAVersion(string? value)
    {
        await Assert.That(DocumentVersion.Create(value).Error.Code).IsEqualTo(DocumentVersion.InvalidCode);
    }
}
