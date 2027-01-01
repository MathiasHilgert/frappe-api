namespace Frappe.Platform.Domain.Tests;

/// <summary>How an address is written for those who carry the mail, who read nothing but ASCII.</summary>
public sealed class DeliverableAddressTests
{
    [Test]
    [Arguments("ana+shop@example.com", "ana+shop@example.com")]
    [Arguments("ana@peña.example", "ana@xn--pea-8ma.example")]
    [Arguments("ana@xn--pea-8ma.example", "ana@xn--pea-8ma.example")]
    [Arguments("niño@example.com", null)]
    [Arguments("josé@peña.example", null)]
    [Arguments("ana@a..example", null)]
    [Arguments("ana", null)]
    public async Task Address_IsWrittenInAscii_OrNobodyCarriesIt(string address, string? written) =>
        await Assert.That(DeliverableAddress.Of(address)).IsEqualTo(written);
}
