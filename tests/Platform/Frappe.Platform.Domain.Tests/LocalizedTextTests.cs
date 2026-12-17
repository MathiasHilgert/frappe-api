namespace Frappe.Platform.Domain.Tests;

public sealed class LocalizedTextTests
{
    [Test]
    public async Task Create_WithTranslations_ReturnsTextReadableByLocale()
    {
        var result = LocalizedText.Create(Translations(("es-AR", "Postres"), ("en", "Desserts")));

        var text = result.Value;

        await Assert.That(text.In("es-AR")).IsEqualTo("Postres");
        await Assert.That(text.In("EN")).IsEqualTo("Desserts");
        await Assert.That(text.In("pt-BR")).IsNull();
    }

    [Test]
    [Arguments("es-MX", "Postres")]
    [Arguments("es", "Postres")]
    [Arguments("en-GB", "Desserts")]
    [Arguments("pt-BR", "Desserts")]
    public async Task For_ReturnsTheClosestTextThenTheFallback(string locale, string expected)
    {
        var text = LocalizedText.Create(Translations(("es", "Postres"), ("en", "Desserts"))).Value;

        await Assert.That(text.For(Locale.Create(locale).Value, Locale.Create("en").Value)).IsEqualTo(expected);
    }

    [Test]
    public async Task For_PrefersTheFallback_ToTheFirstTranslation()
    {
        var text = LocalizedText.Create(Translations(("en", "Desserts"), ("pt", "Sobremesas"))).Value;

        await Assert.That(text.For(Locale.Create("es").Value, Locale.Create("pt-BR").Value)).IsEqualTo("Sobremesas");
    }

    [Test]
    public async Task Create_WithOneBadTranslationAmongGoodOnes_IsStillAnError()
    {
        var locale = LocalizedText.Create(Translations(("es", "Postres"), ("es_AR", "Postres")));
        var text = LocalizedText.Create(Translations(("es", "Postres"), ("en", " ")));

        await Assert.That(locale.Error.Code).IsEqualTo(LocalizedText.LocaleInvalidCode);
        await Assert.That(text.Error.Code).IsEqualTo(LocalizedText.TextBlankCode);
    }

    [Test]
    public async Task For_WithNeitherLocaleNorFallback_StillReturnsAText()
    {
        var text = LocalizedText.Create(Translations(("pt", "Sobremesas"), ("fr", "Desserts"))).Value;

        await Assert.That(text.For(Locale.Create("es").Value)).IsEqualTo("Desserts");
    }

    [Test]
    public async Task Create_WithNoTranslations_ReturnsEmptyError()
    {
        var result = LocalizedText.Create(Translations());

        var error = result.Error;

        await Assert.That(error.Code).IsEqualTo(LocalizedText.EmptyCode);
    }

    [Test]
    [Arguments("e")]
    [Arguments("es_AR")]
    [Arguments("-es")]
    [Arguments("es-")]
    public async Task Create_WithInvalidLocale_ReturnsLocaleInvalidError(string locale)
    {
        var result = LocalizedText.Create(Translations((locale, "Postres")));

        var error = result.Error;

        await Assert.That(error.Code).IsEqualTo(LocalizedText.LocaleInvalidCode);
    }

    [Test]
    public async Task Create_WithBlankText_ReturnsTextBlankError()
    {
        var result = LocalizedText.Create(Translations(("es-AR", " ")));

        var error = result.Error;

        await Assert.That(error.Code).IsEqualTo(LocalizedText.TextBlankCode);
    }

    [Test]
    public async Task Equals_SameTranslationsInAnyOrder_IsEqual()
    {
        var first = LocalizedText.Create(Translations(("es-AR", "Postres"), ("en", "Desserts"))).Value;

        var second = LocalizedText.Create(Translations(("en", "Desserts"), ("ES-ar", "Postres"))).Value;

        await Assert.That(first).IsEqualTo(second);
        await Assert.That(first.GetHashCode()).IsEqualTo(second.GetHashCode());
    }

    [Test]
    public async Task Equals_DifferentText_IsNotEqual()
    {
        var first = LocalizedText.Create(Translations(("en", "Desserts"))).Value;

        var second = LocalizedText.Create(Translations(("en", "Sweets"))).Value;

        await Assert.That(first).IsNotEqualTo(second);
    }

    [Test]
    public async Task Equals_WithOneSharedTranslation_IsNotEqual()
    {
        var first = LocalizedText.Create(Translations(("es", "Postres"), ("en", "Desserts"))).Value;

        var second = LocalizedText.Create(Translations(("es", "Postres"), ("en", "Sweets"))).Value;

        await Assert.That(first).IsNotEqualTo(second);
        await Assert.That(first.GetHashCode()).IsNotEqualTo(second.GetHashCode());
    }

    private static Dictionary<string, string> Translations(params (string Locale, string Text)[] entries) =>
        entries.ToDictionary(entry => entry.Locale, entry => entry.Text, StringComparer.Ordinal);
}
