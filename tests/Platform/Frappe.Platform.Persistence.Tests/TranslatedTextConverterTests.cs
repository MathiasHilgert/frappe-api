using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Conventions;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>The format is in the tables of every module that keeps such a text, so it is written here in full.</summary>
public sealed class TranslatedTextConverterTests
{
    private const string Stored =
        """{"language":"es","original":"Entrada","mode":"automatic","translations":{"en":{"text":"Starter","by":"person","of":"2e97c6d92ba9c208"},"pt-BR":{"text":"Entrada BR","by":"machine","of":"2e97c6d92ba9c208"}}}""";

    private static readonly TranslatedTextConverter Converter = new();

    [Test]
    public async Task Text_IsStoredWithEverythingItHolds_AndReadBackTheSame()
    {
        var text = Text();

        await Assert.That(Converter.ConvertToProvider(text)).IsEqualTo(Stored);
        await Assert.That(Converter.ConvertFromProvider(Stored)).IsEqualTo(text);
    }

    [Test]
    [Arguments(TranslationMode.Manual, "manual")]
    [Arguments(TranslationMode.Original, "original")]
    public async Task Mode_IsStoredByItsName(TranslationMode mode, string name)
    {
        var text = TranslatedText.Write(Tag("es"), Written("Entrada"), mode);

        var stored = $$$"""{"language":"es","original":"Entrada","mode":"{{{name}}}","translations":{}}""";

        await Assert.That(Converter.ConvertToProvider(text)).IsEqualTo(stored);
        await Assert.That(Converter.ConvertFromProvider(stored)).IsEqualTo(text);
    }

    /// <summary>A text with none says nothing of it, so the ones saved before are the same.</summary>
    [Test]
    public async Task LanguagesTurnedOff_AreStoredInOrder()
    {
        const string stored =
            """{"language":"es","original":"Entrada","mode":"automatic","translations":{},"turnedOff":["fr","pt-BR"]}""";
        var text = TranslatedText
            .Write(Tag("es"), Written("Entrada"), TranslationMode.Automatic)
            .TurningOff([Tag("pt-BR"), Tag("fr")])
            .Value;

        await Assert.That(Converter.ConvertToProvider(text)).IsEqualTo(stored);
        await Assert.That(Converter.ConvertFromProvider(stored)).IsEqualTo(text);
    }

    private static TranslatedText Text()
    {
        var text = TranslatedText.Write(Tag("es"), Written("Entrada"), TranslationMode.Automatic);
        return text.Accept(Tag("pt-BR"), "Entrada BR", text.Fingerprint)
            .TranslateByHand(Tag("en"), Written("Starter"))
            .Value;
    }

    private static Locale Tag(string value) => Locale.Create(value).Value;

    private static TranslatableText Written(string value) => TranslatableText.Create(value).Value;
}
