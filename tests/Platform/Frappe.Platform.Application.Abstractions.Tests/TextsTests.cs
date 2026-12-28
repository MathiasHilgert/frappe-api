using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Tests;

public sealed class TextsTests
{
    private static readonly DateOnly Day = new(2027, 2, 3);

    /// <summary>What nobody wrote is English whole, with its dates too.</summary>
    [Test]
    [Arguments("en", "en", "Hello, Ana", "Open since February 3")]
    [Arguments("en-GB", "en-GB", "Hello, Ana", "Open since 3 February")]
    [Arguments("es", "es", "Hola, Ana", "Abierto desde el 3 de febrero")]
    [Arguments("es-MX", "es-MX", "Hola, Ana", "Abierto desde el 3 de febrero")]
    [Arguments("es-AR", "es-AR", "Buenas, Ana", "Abierto desde el 3 de febrero")]
    [Arguments("fr", "en", "Hello, Ana", "Open since February 3")]
    [Arguments("pt-BR", "en", "Hello, Ana", "Open since February 3")]
    public async Task Texts_AreWholeInOneLanguage_AndSayWhichOne(string asked, string told, string hello, string since)
    {
        var texts = Of(asked);

        await Assert.That(texts.Locale.Value).IsEqualTo(told);
        await Assert.That(texts.Get(nameof(GreetingTexts.Hello), "Ana")).IsEqualTo(hello);
        await Assert.That(texts.Get(nameof(GreetingTexts.Since), Day)).IsEqualTo(since);
    }

    [Test]
    public async Task TextALanguageLacks_IsTheEnglishOne() =>
        await Assert.That(Of("es-AR").Get(nameof(GreetingTexts.Only))).IsEqualTo("Only here");

    [Test]
    public async Task TextThatIsNotThere_IsNotSaidEmpty() =>
        await Assert
            .That(() => Of("es").Get("Goodbye"))
            .Throws<KeyNotFoundException>()
            .WithMessageContaining("Goodbye", StringComparison.Ordinal);

    private static Texts Of(string language) => Texts.Of(GreetingTexts.ResourceManager, Locale.Create(language).Value);
}
