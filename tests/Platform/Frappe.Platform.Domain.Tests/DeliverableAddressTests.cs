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
    [Arguments("ana@a.example\uFF0Ceva\uFF20b.example", null)]
    [Arguments("ana@a.example\uFF1Beva\uFF20b.example", null)]
    [Arguments("ana@a\uFF1Ceva\uFF20b.example\uFF1E", null)]
    public async Task Address_IsWrittenInAscii_OrNobodyCarriesIt(string address, string? written) =>
        await Assert.That(DeliverableAddress.Of(address)).IsEqualTo(written);

    [Test]
    [Arguments("ana+shop@example.com", "ana+shop@example.com")]
    [Arguments("ana@peña.example", "ana@peña.example")]
    [Arguments("ana@xn--pea-8ma.example", "ana@peña.example")]
    [Arguments("ana@XN--PEA-8MA.example", "ana@peña.example")]
    [Arguments("ana@pen\u0303a.example", "ana@peña.example")]
    [Arguments("ana@peña\u3002example", "ana@peña.example")]
    [Arguments("ana@straße.example", "ana@straße.example")]
    [Arguments("ana@strasse.example", "ana@strasse.example")]
    [Arguments("ana@ab--cd.example", "ana@ab--cd.example")]
    [Arguments("ana@xn--mgba3gch31f060k.example", "ana@xn--mgba3gch31f060k.example")]
    [Arguments("ana@xn--abc.example", null)]
    [Arguments("ana@exam\u3164ple.com", null)]
    [Arguments("ana@exam\u00ADple.com", null)]
    [Arguments("niño@example.com", null)]
    [Arguments("ana@a.example\uFF0Ceva\uFF20b.example", null)]
    public async Task Address_IsReadInOneWay_HoweverItsDomainIsWritten(string address, string? read)
    {
        await Assert.That(DeliverableAddress.Readable(address)).IsEqualTo(read);
        if (read is not null)
        {
            await Assert.That(DeliverableAddress.Readable(read)).IsEqualTo(read);
            await Assert
                .That(DeliverableAddress.Of(read))
                .IsEqualTo(DeliverableAddress.Of(address), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Test]
    public async Task AddressLongerThanAnyOther_IsNotEvenRead()
    {
        var host = string.Join('.', Enumerable.Repeat("example", 32));

        await Assert.That(DeliverableAddress.Of($"ana@{host}")).IsNull();
        await Assert.That(DeliverableAddress.Readable($"ana@{host}")).IsNull();
    }

    [Test]
    public async Task AddressTooLongInAscii_IsRefused_WhicheverWayItIsWritten()
    {
        var readable = $"{new string('a', 64)}@{string.Concat(Enumerable.Repeat($"{new string('ñ', 30)}.", 5))}example";
        var domain = new System.Globalization.IdnMapping().GetAscii(readable[65..]);

        await Assert.That(readable.Length).IsLessThan(ContactText.MaxEmailLength);
        await Assert.That(DeliverableAddress.Readable(readable)).IsNull();
        await Assert.That(DeliverableAddress.Readable($"{readable[..65]}{domain}")).IsNull();
    }
}
