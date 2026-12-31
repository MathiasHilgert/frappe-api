namespace Frappe.Platform.Domain.Tests;

/// <summary>What people write when somebody asks how to reach a place, and how it is kept.</summary>
public sealed class ContactTextTests
{
    [Test]
    [Arguments("+54 9 11 5555-0000", "+5491155550000")]
    [Arguments("+1 (212) 555.0100", "+12125550100")]
    [Arguments("+1234567", "+1234567")]
    [Arguments("+123456789012345", "+123456789012345")]
    [Arguments(null, null)]
    [Arguments("", null)]
    [Arguments("11 5555-0000", null)]
    [Arguments("+0 11 5555 0000", null)]
    [Arguments("+123456", null)]
    [Arguments("+1234567890123456", null)]
    [Arguments("+54 911 CALL", null)]
    [Arguments("+54                                        9 11 5555 0000", null)]
    public async Task Phone_IsKeptAsItIsDialled(string? written, string? kept) =>
        await Assert.That(ContactText.Phone(written)).IsEqualTo(kept);

    [Test]
    [Arguments(" hola+web@la.esquina.com.ar ", "hola+web@la.esquina.com.ar")]
    [Arguments(null, null)]
    [Arguments("hola", null)]
    [Arguments("hola@laesquina", null)]
    [Arguments("hola@.com", null)]
    [Arguments("Ana <ana@laesquina.com>", null)]
    [Arguments("\"ana\"@laesquina.com", null)]
    [Arguments("ana(work)@laesquina.com", null)]
    [Arguments("ana@[127.0.0.1]", null)]
    [Arguments("ana@laesquina.com, eva@laesquina.com", null)]
    [Arguments("ho\u200Bla@laesquina.com", null)]
    public async Task Email_IsAnAddressAlone(string? written, string? kept) =>
        await Assert.That(ContactText.Email(written)).IsEqualTo(kept);

    [Test]
    [Arguments("laesquina.com", "https://laesquina.com")]
    [Arguments(" https://laesquina.com/carta?dia=hoy ", "https://laesquina.com/carta?dia=hoy")]
    [Arguments("http://laesquina.com", "http://laesquina.com")]
    [Arguments("ñandú.com.ar", "https://ñandú.com.ar")]
    [Arguments(null, null)]
    [Arguments("laesquina", null)]
    [Arguments("javascript://laesquina.com/%0aalert(1)", null)]
    [Arguments("ftp://laesquina.com", null)]
    [Arguments("https://laesquina.com@evil.example", null)]
    [Arguments("https://127.0.0.1", null)]
    [Arguments("https://la esquina.com", null)]
    [Arguments("https://laesquina..com", null)]
    [Arguments("https:\\\\laesquina.com", null)]
    [Arguments("https://laesquina.com/\"onclick=x", null)]
    [Arguments("https://laesquina.com/<script", null)]
    [Arguments("https://laesquina.com/>", null)]
    [Arguments("https://la\u202Eesquina.com", null)]
    [Arguments("xn--ñ.com", null)]
    [Arguments("\u0301.com", null)]
    public async Task Website_IsKeptAsAnAddressToOpen(string? written, string? kept) =>
        await Assert.That(ContactText.Website(written)).IsEqualTo(kept);

    [Test]
    [Arguments("@la.esquina", "la.esquina", "la.esquina", "la.esquina", null)]
    [Arguments(" la_esquina\n", "la_esquina", null, "la_esquina", "la_esquina")]
    [Arguments("la-esquina", null, "la-esquina", null, null)]
    [Arguments("..", null, null, null, null)]
    [Arguments("..a", "..a", "..a", "..a", null)]
    [Arguments("@", null, null, null, null)]
    [Arguments("@@laesquina", null, null, null, null)]
    [Arguments("https://x.com/laesquina", null, null, null, null)]
    [Arguments("ñandú", null, null, null, null)]
    [Arguments(null, null, null, null, null)]
    public async Task User_IsTheNameAlone_WithWhatItsNetworkLets(
        string? written,
        string? instagram,
        string? facebook,
        string? tikTok,
        string? x
    )
    {
        await Assert.That(ContactText.Instagram(written)).IsEqualTo(instagram);
        await Assert.That(ContactText.Facebook(written)).IsEqualTo(facebook);
        await Assert.That(ContactText.TikTok(written)).IsEqualTo(tikTok);
        await Assert.That(ContactText.X(written)).IsEqualTo(x);
    }

    /// <summary>The length a module gives its column, and says in its description, is the one that is taken.</summary>
    [Test]
    public async Task EachOne_IsAsLongAsItSays()
    {
        const string Site = "https://laesquina.com/";
        const string Host = "@laesquina.com";

        await Assert.That(Longest(ContactText.Instagram)).IsEqualTo(ContactText.MaxInstagramLength);
        await Assert.That(Longest(ContactText.Facebook)).IsEqualTo(ContactText.MaxFacebookLength);
        await Assert.That(Longest(ContactText.TikTok)).IsEqualTo(ContactText.MaxTikTokLength);
        await Assert.That(Longest(ContactText.X)).IsEqualTo(ContactText.MaxXLength);
        await Assert
            .That(Longest(text => ContactText.Website(Site + text)) + Site.Length)
            .IsEqualTo(ContactText.MaxWebsiteLength);
        await Assert
            .That(Longest(text => ContactText.Email(text + Host)) + Host.Length)
            .IsEqualTo(ContactText.MaxEmailLength);
    }

    private static int Longest(Func<string, string?> read) =>
        Enumerable.Range(1, 300).Last(length => read(new string('a', length)) is not null);
}
