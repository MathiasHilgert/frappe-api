namespace Frappe.Platform.Domain.Tests;

public sealed class WrittenTextTests
{
    [Test]
    [Arguments("", 0)]
    [Arguments("Ñandú", 5)]
    [Arguments("🍕🍕", 2)]
    public async Task Length_IsOfCharacters_AndAnEmojiIsOne(string text, int length) =>
        await Assert.That(WrittenText.LengthOf(text)).IsEqualTo(length);

    [Test]
    [Arguments("La Esquina")]
    [Arguments("ليلى")]
    [Arguments("👩\u200D🍳")]
    [Arguments("می\u200Cخواهم")]
    [Arguments("O'Connor & Hijos \u00A9")]
    [Arguments("7")]
    public async Task WhatAPersonWrites_IsPlain(string text) => await Assert.That(WrittenText.IsPlain(text)).IsTrue();

    /// <summary>In these a joiner changes how the letters are drawn, so whoever looks sees it.</summary>
    [Test]
    [Arguments("ه\u200D")]
    [Arguments("ک\u200Cتاب\u200Cها")]
    [Arguments("क\u094D\u200Dष")]
    [Arguments("क\u094D\u200Cष")]
    [Arguments("র\u200D\u09CDয")]
    [Arguments("ශ\u0DCA\u200Dරී")]
    [Arguments("🏳\uFE0F\u200D🌈")]
    [Arguments("👩🏽\u200D🚀")]
    [Arguments("🤦\u200D♂\uFE0F")]
    [Arguments("🙂\u200D↔\uFE0F")]
    [Arguments("👨\u200D👩\u200D👧\u200D👦")]
    [Arguments("👩\u200D\U0001FBFA")]
    public async Task JoinerThatIsSeen_IsPlain(string text) => await Assert.That(WrittenText.IsPlain(text)).IsTrue();

    /// <summary>Two names that nobody tells apart by looking at them.</summary>
    [Test]
    [Arguments("La Es\u200Dquina")]
    [Arguments("La Es\u200Cquina")]
    [Arguments("La\u200D Esquina")]
    [Arguments("La Esquina\u200D")]
    [Arguments("\u200CLa Esquina")]
    [Arguments("Ку\u200Dхня")]
    [Arguments("Ταβέ\u200Cρνα")]
    [Arguments("7\u200D7")]
    [Arguments("La\u0301\u200D Esquina")]
    [Arguments("寿\u200D司")]
    [Arguments("👩\u200D")]
    [Arguments("👩\u200Dana")]
    [Arguments("Ana\u200D👩")]
    [Arguments("👩\u200C🍳")]
    [Arguments("👩\u200D\u200D🍳")]
    [Arguments("می\u200C\u200Cخواهم")]
    [Arguments("Ana\u200Cمی")]
    [Arguments("می\u200CAna")]
    public async Task JoinerThatNobodySees_IsNotPlain(string text)
    {
        await Assert.That(WrittenText.IsPlain(text)).IsFalse();
        await Assert.That(WrittenText.IsPlain(text, hasLines: true)).IsFalse();
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    [Arguments("\u200D")]
    [Arguments("\u3164")]
    [Arguments("\u2800")]
    [Arguments("\u0301")]
    [Arguments("\uFE0F")]
    [Arguments("\u20DD")]
    public async Task WhatNobodySees_IsNot(string text) => await Assert.That(WrittenText.IsPlain(text)).IsFalse();

    [Test]
    [Arguments("La\u0000 Esquina")]
    [Arguments("La\u0007 Esquina")]
    [Arguments("La \u202Eaniuqse")]
    [Arguments("La\u200B Esquina")]
    [Arguments("La\u2028Esquina")]
    [Arguments("La\u2029Esquina")]
    [Arguments("La\uFFFD Esquina")]
    [Arguments("La\uE000 Esquina")]
    [Arguments("La\uFDD0 Esquina")]
    [Arguments("La\uFDEF Esquina")]
    [Arguments("La\uFFFE Esquina")]
    [Arguments("La\U0001FFFF Esquina")]
    public async Task WhatHidesOrIsNoCharacter_IsNotPlain_WhateverIsAroundIt(string text)
    {
        await Assert.That(WrittenText.IsPlain(text)).IsFalse();
        await Assert.That(WrittenText.IsPlain(text, hasLines: true)).IsFalse();
        await Assert.That(WrittenText.IsAddress(text.Replace(" ", string.Empty, StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    [Arguments("La\nEsquina")]
    [Arguments("La\r\nEsquina")]
    [Arguments("La\tEsquina")]
    public async Task Lines_AreForWhatMayHaveThem(string text)
    {
        await Assert.That(WrittenText.IsPlain(text)).IsFalse();
        await Assert.That(WrittenText.IsPlain(text, hasLines: true)).IsTrue();
    }

    [Test]
    [Arguments("https://laesquina.com/carta?dia=hoy", true)]
    [Arguments("https://ñandú.com.ar", true)]
    [Arguments("https://la esquina.com", false)]
    [Arguments("https://la\u00A0esquina.com", false)]
    [Arguments("https://la\u200Desquina.com", false)]
    [Arguments("https://la\u3164esquina.com", false)]
    [Arguments("https://laesquina.com/\n", false)]
    public async Task Address_HasNothingThatIsNotSeen(string address, bool isSeen) =>
        await Assert.That(WrittenText.IsAddress(address)).IsEqualTo(isSeen);

    /// <summary>What Unicode calls a letter, a mark or a symbol, and every font draws as nothing.</summary>
    [Test]
    public async Task Blanks_AreInNoAddress()
    {
        int[] blanks =
        [
            0x034F,
            0x115F,
            0x1160,
            0x17B4,
            0x17B5,
            .. Enumerable.Range(0x180B, 5),
            0x2800,
            0x3164,
            .. Enumerable.Range(0xFE00, 16),
            0xFFA0,
            .. Enumerable.Range(0xE0100, 240),
        ];

        foreach (var blank in blanks)
        {
            await Assert
                .That(WrittenText.IsAddress($"https://la{char.ConvertFromUtf32(blank)}esquina.com"))
                .IsFalse()
                .Because($"U+{blank:X4}");
        }
    }

    /// <summary>A code that is only free may be an emoji next year, and a phone may know it before this server.</summary>
    [Test]
    public async Task CodeNobodyUsesYet_IsPlain() => await Assert.That(WrittenText.IsPlain("Hola \U0001FBFA")).IsTrue();
}
