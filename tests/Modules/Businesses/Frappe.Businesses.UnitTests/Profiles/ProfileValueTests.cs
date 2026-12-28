using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Profiles;

/// <summary>What a business may write of itself, and how it is kept.</summary>
public sealed class ProfileValueTests
{
    [Test]
    [Arguments(" La Esquina ", "La Esquina")]
    [Arguments("Café & Té №5", "Café & Té №5")]
    [Arguments("می‌خواهم", "می‌خواهم")]
    [Arguments("🧑‍🍳 Cocina", "🧑‍🍳 Cocina")]
    public async Task Name_IsKeptWithoutTheSpacesAroundIt(string written, string kept) =>
        await Assert.That(BusinessName.Create(written).Value.Value).IsEqualTo(kept);

    [Test]
    [Arguments(null, BusinessName.BlankCode)]
    [Arguments("  ", BusinessName.BlankCode)]
    [Arguments("La\u202EEsquina", BusinessName.UnreadableCode)]
    [Arguments("La\u200BEsquina", BusinessName.UnreadableCode)]
    [Arguments("La\0Esquina", BusinessName.UnreadableCode)]
    [Arguments("La\nEsquina", BusinessName.UnreadableCode)]
    [Arguments("La\u2028Esquina", BusinessName.UnreadableCode)]
    [Arguments("La\uD800Esquina", BusinessName.UnreadableCode)]
    [Arguments("Bar\U000E0041\U000E0042", BusinessName.UnreadableCode)]
    [Arguments("\u200D", BusinessName.UnreadableCode)]
    [Arguments("\u3164", BusinessName.UnreadableCode)]
    [Arguments("\u2800 \u115F", BusinessName.UnreadableCode)]
    [Arguments("\uFE0F", BusinessName.UnreadableCode)]
    [Arguments("\u034F\u0301", BusinessName.UnreadableCode)]
    public async Task NameThatNobodyCouldRead_IsRefused(string? written, string code) =>
        await Assert.That(BusinessName.Create(written).Error.Code).IsEqualTo(code);

    [Test]
    [Arguments("a", 80, true)]
    [Arguments("a", 81, false)]
    [Arguments("🍕", 80, true)]
    [Arguments("🍕", 81, false)]
    public async Task NameAndPhrase_HaveUpTo80Characters(string character, int length, bool isTaken)
    {
        var text = string.Concat(Enumerable.Repeat(character, length));

        await Assert.That(BusinessName.Create(text).IsSuccess).IsEqualTo(isTaken);
        await Assert.That(Phrase.Create(text).IsSuccess).IsEqualTo(isTaken);
    }

    [Test]
    public async Task Description_HasLines_AndUpTo1000Characters()
    {
        await Assert.That(Description.Create("Cocina de barrio.\r\n\tDesde 1998.").IsSuccess).IsTrue();
        await Assert.That(Description.Create(new string('a', 1000)).IsSuccess).IsTrue();
        await Assert.That(Description.Create(new string('a', 1001)).Error.Code).IsEqualTo(Description.TooLongCode);
        await Assert.That(Description.Create(" ").Error.Code).IsEqualTo(Description.BlankCode);
        await Assert.That(Description.Create("a\0b").Error.Code).IsEqualTo(Description.UnreadableCode);
        await Assert.That(Phrase.Create("a\nb").Error.Code).IsEqualTo(Phrase.UnreadableCode);
        await Assert.That(Phrase.Create(null).Error.Code).IsEqualTo(Phrase.BlankCode);
    }

    [Test]
    public async Task Text_IsTranslatedByItself_FromTheLanguageItIsWrittenIn()
    {
        var spanish = Locale.Create("es").Value;

        var phrase = Phrase.Create("Sobremesas largas").Value.In(spanish);
        var description = Description.Create("Cocina de barrio").Value.In(spanish);

        await Assert.That(phrase.Mode).IsEqualTo(TranslationMode.Automatic);
        await Assert.That(phrase.LanguageFor(spanish)).IsEqualTo(spanish);
        await Assert.That(description.Mode).IsEqualTo(TranslationMode.Automatic);
        await Assert.That(description.For(spanish)).IsEqualTo("Cocina de barrio");
    }

    [Test]
    [Arguments("+54 9 11 5555-0000", "+5491155550000")]
    [Arguments("+1 (212) 555.0100", "+12125550100")]
    [Arguments("+1234567", "+1234567")]
    [Arguments("+123456789012345", "+123456789012345")]
    public async Task Telephone_IsKeptAsItIsDialled(string written, string kept) =>
        await Assert.That(PhoneNumber.Create(written).Value.Value).IsEqualTo(kept);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("11 5555-0000")]
    [Arguments("+0 11 5555 0000")]
    [Arguments("+123456")]
    [Arguments("+1234567890123456")]
    [Arguments("+54 911 CALL")]
    [Arguments("+5491155550000\n; drop")]
    [Arguments("+54                                        9 11 5555 0000")]
    public async Task WhatIsNoTelephone_IsRefused(string? written) =>
        await Assert.That(PhoneNumber.Create(written).Error.Code).IsEqualTo(PhoneNumber.InvalidCode);

    [Test]
    [Arguments("laesquina.com", "https://laesquina.com")]
    [Arguments(" https://laesquina.com/carta?dia=hoy ", "https://laesquina.com/carta?dia=hoy")]
    [Arguments("http://laesquina.com", "http://laesquina.com")]
    [Arguments("ñandú.com.ar", "https://ñandú.com.ar")]
    public async Task Site_IsKeptAsAnAddressToOpen(string written, string kept) =>
        await Assert.That(Website.Create(written).Value.Value).IsEqualTo(kept);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("laesquina")]
    [Arguments("javascript://laesquina.com/%0aalert(1)")]
    [Arguments("ftp://laesquina.com")]
    [Arguments("https://laesquina.com@evil.example")]
    [Arguments("https://127.0.0.1")]
    [Arguments("https://la esquina.com")]
    [Arguments("https://laesquina..com")]
    [Arguments("https:\\\\laesquina.com")]
    [Arguments("https://laesquina.com/\"onclick=x")]
    [Arguments("https://laesquina.com/<script")]
    [Arguments("https://laesquina.com/>")]
    [Arguments("https://la\u202Eesquina.com")]
    [Arguments("https://laesquina.com/\u202Egpj.exe")]
    [Arguments("https://la\u200Desquina.com")]
    [Arguments("https://laesquina.com/\u3164")]
    public async Task WhatIsNoSite_IsRefused(string? written) =>
        await Assert.That(Website.Create(written).Error.Code).IsEqualTo(Website.InvalidCode);

    [Test]
    public async Task Site_HasUpTo200Characters()
    {
        var start = "https://laesquina.com/";

        await Assert.That(Website.Create(start.PadRight(200, 'a')).IsSuccess).IsTrue();
        await Assert.That(Website.Create(start.PadRight(201, 'a')).IsSuccess).IsFalse();
    }

    [Test]
    [Arguments("hola@laesquina.com", true)]
    [Arguments(" hola+web@la.esquina.com.ar ", true)]
    [Arguments("hola", false)]
    [Arguments("hola@laesquina", false)]
    [Arguments("hola@.com", false)]
    [Arguments("Ana <ana@laesquina.com>", false)]
    [Arguments("ana@laesquina.com, eva@laesquina.com", false)]
    [Arguments("hola@la\u202Eesquina.com", false)]
    [Arguments("ho\u200Bla@laesquina.com", false)]
    [Arguments("ho\u200Dla@laesquina.com", false)]
    [Arguments(null, false)]
    public async Task Mail_IsAnAddressAlone(string? written, bool isTaken)
    {
        var read = ContactEmail.Create(written);

        await Assert.That(read.IsSuccess).IsEqualTo(isTaken);
        if (isTaken)
            await Assert.That(read.Value.Value).IsEqualTo(written!.Trim());
        else
            await Assert.That(read.Error.Code).IsEqualTo(ContactEmail.InvalidCode);
    }

    [Test]
    public async Task WhatMayBeOfAPerson_NeverAppearsInALog()
    {
        await Assert.That(PhoneNumber.Create("+5491155550000").Value.ToString()).IsEqualTo("***");
        await Assert.That(ContactEmail.Create("hola@laesquina.com").Value.ToString()).IsEqualTo("***");
    }

    [Test]
    [Arguments("@la.esquina_1")]
    [Arguments("la.esquina_1")]
    public async Task User_IsKeptWithoutItsAt_AndItsLinkIsMadeFromIt(string written)
    {
        await Assert.That(InstagramUser.Create(written).Value.Link).IsEqualTo("https://instagram.com/la.esquina_1");
        await Assert.That(TikTokUser.Create(written).Value.Link).IsEqualTo("https://tiktok.com/@la.esquina_1");
        await Assert.That(XUser.Create("@laesquina_1").Value.Link).IsEqualTo("https://x.com/laesquina_1");
        await Assert
            .That(FacebookUser.Create("@la.esquina-1").Value.Link)
            .IsEqualTo("https://facebook.com/la.esquina-1");
    }

    [Test]
    [Arguments(null)]
    [Arguments("@")]
    [Arguments("@@laesquina")]
    [Arguments("https://instagram.com/laesquina")]
    [Arguments("la esquina")]
    [Arguments("laesquina?x=1")]
    [Arguments("laesquina\n")]
    [Arguments("ñandú")]
    public async Task LinkOrAnythingElse_IsNoUser(string? written)
    {
        // The end of a line is of whoever pasted it, and is left out.
        var pasted = written is "laesquina\n";

        await Assert.That(InstagramUser.Create(written).IsSuccess).IsEqualTo(pasted);
        await Assert.That(FacebookUser.Create(written).IsSuccess).IsEqualTo(pasted);
        await Assert.That(TikTokUser.Create(written).IsSuccess).IsEqualTo(pasted);
        await Assert.That(XUser.Create(written).IsSuccess).IsEqualTo(pasted);
    }

    /// <summary>A link to it would open the front page of the network.</summary>
    [Test]
    [Arguments(".", false)]
    [Arguments("..", false)]
    [Arguments("@...", false)]
    [Arguments("..a", true)]
    public async Task DotsAlone_AreNoUser(string written, bool isTaken)
    {
        await Assert.That(InstagramUser.Create(written).IsSuccess).IsEqualTo(isTaken);
        await Assert.That(FacebookUser.Create(written).IsSuccess).IsEqualTo(isTaken);
        await Assert.That(TikTokUser.Create(written).IsSuccess).IsEqualTo(isTaken);
    }

    [Test]
    public async Task User_IsAsLongAsItsNetworkSays()
    {
        await Assert.That(Longest(length => InstagramUser.Create(new('a', length)).IsSuccess)).IsEqualTo(30);
        await Assert.That(Longest(length => FacebookUser.Create(new('a', length)).IsSuccess)).IsEqualTo(75);
        await Assert.That(Longest(length => TikTokUser.Create(new('a', length)).IsSuccess)).IsEqualTo(24);
        await Assert.That(Longest(length => XUser.Create(new('a', length)).IsSuccess)).IsEqualTo(15);
    }

    [Test]
    public async Task Card_SaysWhatTheProfileSays()
    {
        var profile = BusinessBuilder.Profile(BusinessId.New());

        var card = BusinessCard.Of(profile);

        await Assert.That(card.BusinessId).IsEqualTo(profile.Id);
        await Assert.That(card.Name).IsEqualTo(profile.Name);
        await Assert.That(card.MainType).IsEqualTo(profile.MainType);
        await Assert.That(card.Language).IsEqualTo(profile.Language);
    }

    private static int Longest(Func<int, bool> isTaken) => Enumerable.Range(1, 100).Last(isTaken);
}
