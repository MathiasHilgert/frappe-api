namespace Frappe.Platform.Domain.Tests;

public sealed class LocaleTests
{
    [Test]
    [Arguments("es", "es")]
    [Arguments("ES-ar", "es-AR")]
    [Arguments("zh-hANT-tw", "zh-Hant-TW")]
    [Arguments("es-419", "es-419")]
    [Arguments("sl-1994", "sl-1994")]
    [Arguments("de-a1b2", "de-a1b2")]
    [Arguments("es-aaaaaaaa-bbbbbbbb-cccccccc-ddddd", "es-aaaaaaaa-bbbbbbbb-cccccccc-ddddd")]
    public async Task Create_WritesATagOneWay(string tag, string expected)
    {
        var locale = Locale.Create(tag).Value;

        await Assert.That(locale.Value).IsEqualTo(expected);
        await Assert.That(locale).IsEqualTo(Locale.Create(expected).Value);
    }

    [Test]
    public async Task Language_IsTheFirstSubtag()
    {
        await Assert.That(Locale.Create("es-AR").Value.Language).IsEqualTo("es");
        await Assert.That(Locale.Create("es").Value.Language).IsEqualTo("es");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("*")]
    [Arguments("e")]
    [Arguments("es_AR")]
    [Arguments("-es")]
    [Arguments("es-")]
    [Arguments("es--AR")]
    [Arguments("es-ninechars")]
    [Arguments("es-x")]
    [Arguments("12-AR")]
    [Arguments("e1-AR")]
    [Arguments("es-A_")]
    [Arguments("es-aaaaaaaa-bbbbbbbb-cccccccc-dddddddd")]
    public async Task Create_WithSomethingElse_ReturnsInvalid(string? tag)
    {
        await Assert.That(Locale.Create(tag).Error.Code).IsEqualTo(Locale.InvalidCode);
    }

    [Test]
    [Arguments("es", null)]
    [Arguments("es-AR", "es")]
    [Arguments("zh-Hant-TW", "zh-Hant")]
    [Arguments("en-x-twain", "en")]
    public async Task Parent_IsTheNextMoreGeneralLocale(string tag, string? parent)
    {
        await Assert.That(Locale.Create(tag).Value.Parent?.Value).IsEqualTo(parent);
    }
}
