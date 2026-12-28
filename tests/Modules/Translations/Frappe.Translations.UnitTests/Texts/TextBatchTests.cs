namespace Frappe.Translations.UnitTests.Texts;

public sealed class TextBatchTests
{
    [Test]
    public async Task Batch_WithNoText_IsRefused() =>
        await Assert.That(Create().Error.Code).IsEqualTo(TextBatch.EmptyCode);

    [Test]
    public async Task BatchOfNothing_IsForWhatOnlyWithdraws() =>
        await Assert.That(TextBatch.None(Locale.Create("es").Value).Texts).IsEmpty();

    [Test]
    public async Task Batch_TakesAsManyTextsAsItsLimit_AndNoMore()
    {
        SourceText[] most = [.. Enumerable.Range(1, 3).Select(key => TextFixtures.Text($"{key}", "Flan"))];

        await Assert.That(Create(most).IsSuccess).IsTrue();
        await Assert
            .That(Create([.. most, TextFixtures.Text("4", "Flan")]).Error.Code)
            .IsEqualTo(TextBatch.TooLargeCode);
    }

    [Test]
    public async Task Batch_CountsBytes_AndTheContextToo()
    {
        // The key is a byte, the kind 18 and what is around it 20: 'í' takes two.
        const int Left = 200 - (1 + 18 + 20);

        await Assert.That(Create(TextFixtures.Text("1", new string('x', Left))).IsSuccess).IsTrue();
        await Assert
            .That(Create(TextFixtures.Text("1", new string('x', Left - 1) + 'ñ')).Error.Code)
            .IsEqualTo(TextBatch.TooLargeCode);
    }

    [Test]
    public async Task Batch_CountsAllItsTextsTogether()
    {
        var half = new string('x', 80);

        await Assert.That(Create(TextFixtures.Text("1", half)).IsSuccess).IsTrue();
        await Assert
            .That(Create(TextFixtures.Text("1", half), TextFixtures.Text("2", half)).Error.Code)
            .IsEqualTo(TextBatch.TooLargeCode);
    }

    [Test]
    public async Task Batch_WithAKeyTwice_IsRefused()
    {
        var result = Create(TextFixtures.Text("name", "Flan"), TextFixtures.Text("name", "Budín"));

        await Assert.That(result.Error.Code).IsEqualTo(TextBatch.KeysRepeatedCode);
    }

    [Test]
    [Arguments("es", "de,en,pt,pt-BR")]
    [Arguments("es-AR", "de,en,pt,pt-BR")]
    [Arguments("pt", "de,en,es")]
    [Arguments("fr", "de,en,es,pt,pt-BR")]
    public async Task Text_IsNeverTranslatedToItsOwnLanguage_InAnyVariant(string from, string expected)
    {
        Locale[] given = [.. "de,en,es,pt,pt-BR".Split(',').Select(TextFixtures.Tag)];

        var languages = TargetLanguages.Of(TextFixtures.Tag(from), given);

        await Assert.That(string.Join(',', languages)).IsEqualTo(expected);
    }

    private static Platform.Primitives.Result<TextBatch> Create(params SourceText[] texts) =>
        TextBatch.Create(TextFixtures.Spanish, texts, TextFixtures.Limits);
}
