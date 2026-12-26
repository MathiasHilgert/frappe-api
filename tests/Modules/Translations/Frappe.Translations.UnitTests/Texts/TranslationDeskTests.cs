using Frappe.Translations.Application;
using Frappe.Translations.Application.Texts;

namespace Frappe.Translations.UnitTests.Texts;

public sealed class TranslationDeskTests
{
    private static readonly Locale English = TextFixtures.English;
    private static readonly Locale German = TextFixtures.German;

    private readonly FakeProvider _provider = new();
    private readonly FakeMemory _memory = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Test]
    public async Task Texts_AreTranslatedToEveryLanguage_EachByItsKey()
    {
        var outcomes = await AskAsync(
            TextFixtures.Batch(TextFixtures.Text("name", "Flan"), TextFixtures.Text("other", "Budín"))
        );

        await Assert.That(outcomes.Select(one => one.Language)).IsEquivalentTo([English, German]);
        await Assert.That(outcomes.Select(one => one.Failure)).ContainsOnly(failure => failure is null);
        await Assert.That(outcomes[0].Texts["name"]).IsEqualTo("en:Flan");
        await Assert.That(outcomes[0].Texts["other"]).IsEqualTo("en:Budín");
        await Assert.That(outcomes[1].Texts["name"]).IsEqualTo("de:Flan");
    }

    [Test]
    public async Task OnlyTheTextsThatShareAContext_GoInOneCall()
    {
        await AskAsync(
            TextFixtures.Batch(
                TextFixtures.Text("1", "Provoleta"),
                TextFixtures.Text("2", "Flan", TextFixtures.Dish("Postres")),
                TextFixtures.Text("3", "Empanada")
            ),
            English
        );

        var calls = _provider.Asked.Select(call => $"{call.Context.Surrounding[0]}={string.Join(',', call.Texts)}");
        await Assert.That(calls).IsEquivalentTo(["Categoría: Entradas=Provoleta,Empanada", "Categoría: Postres=Flan"]);
    }

    [Test]
    public async Task WhatIsRemembered_IsNotPaidAgain_AndTheRestIs()
    {
        await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Flan")), English);

        var outcomes = await AskAsync(
            TextFixtures.Batch(TextFixtures.Text("b", "Flan"), TextFixtures.Text("c", "Budín")),
            English
        );

        await Assert.That(_provider.Asked[^1].Texts).IsEquivalentTo(["Budín"]);
        await Assert.That(outcomes[0].Texts["b"]).IsEqualTo("en:Flan");
        await Assert.That(outcomes[0].Texts["c"]).IsEqualTo("en:Budín");
        await Assert.That(_memory.Lifetime).IsEqualTo(TimeSpan.FromDays(30));
    }

    [Test]
    public async Task SameText_WithAnotherContextOrLanguage_IsAnotherTranslation()
    {
        await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Entrada")), English);
        await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Entrada", TextFixtures.Dish("Eventos"))), English);
        await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Entrada")), German);

        await Assert.That(_provider.Asked.Count).IsEqualTo(3);
    }

    [Test]
    public async Task LanguageThatFails_HoldsBackNoOther_AndIsNotRemembered()
    {
        _provider.Fails[German] = FailureReason.Unavailable;
        var batch = TextFixtures.Batch(TextFixtures.Text("a", "Flan"));

        var first = await AskAsync(batch);
        _provider.Fails.Clear();
        var second = await AskAsync(batch);

        await Assert.That(first.Single(one => one.Language == English).Texts["a"]).IsEqualTo("en:Flan");
        await Assert.That(first.Single(one => one.Language == German).Failure).IsEqualTo(FailureReason.Unavailable);
        await Assert.That(first.Single(one => one.Language == German).Texts).IsEmpty();
        await Assert.That(second.Single(one => one.Language == German).Texts["a"]).IsEqualTo("de:Flan");
        await Assert.That(_provider.Asked.Count(call => call.To == English)).IsEqualTo(1);
    }

    [Test]
    public async Task LanguageNobodyGives_SaysSo_AndIsNotAsked()
    {
        var outcomes = await AskAsync(
            TextFixtures.Batch(TextFixtures.Text("a", "Flan")),
            TextFixtures.Tag("ja"),
            TextFixtures.Tag("es-AR")
        );

        await Assert.That(outcomes.Select(one => one.Failure)).ContainsOnly(one => one == FailureReason.NotSupported);
        await Assert.That(_provider.Asked).IsEmpty();
    }

    [Test]
    public async Task ProviderThatDoesNotAnswerInTime_IsGivenUp_AndWhatDidAnswerIsGiven()
    {
        _provider.Hangs = German;

        var outcomes = await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Flan")));

        await Assert.That(outcomes.Single(one => one.Language == English).Failure).IsNull();
        await Assert.That(outcomes.Single(one => one.Language == German).Failure).IsEqualTo(FailureReason.Unavailable);
    }

    [Test]
    public async Task CallerThatLeaves_IsNotAnswered()
    {
        _provider.Hangs = German;
        using var left = new CancellationTokenSource();
        var asking = Desk()
            .TranslateAsync(
                TextFixtures.Batch(TextFixtures.Text("a", "Flan")),
                [German],
                TimeSpan.FromMinutes(1),
                left.Token
            );

        await left.CancelAsync();

        await Assert.That(async () => await asking).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task OpenUnitOfWork_IsRefused_BeforeAnythingIsPaid()
    {
        _unitOfWork.IsOpen = true;

        await Assert
            .That(async () => await AskAsync(TextFixtures.Batch(TextFixtures.Text("a", "Flan"))))
            .Throws<InvalidOperationException>();
        await Assert.That(_provider.Asked).IsEmpty();
    }

    private TranslationDesk Desk() =>
        new(
            _provider,
            _memory,
            new TranslationSettings(TimeSpan.FromDays(30), TimeSpan.FromSeconds(5), TextFixtures.Limits),
            _unitOfWork
        );

    private Task<IReadOnlyList<LanguageOutcome>> AskAsync(TextBatch batch, params Locale[] languages) =>
        Desk()
            .TranslateAsync(
                batch,
                languages.Length == 0 ? [English, German] : languages,
                TimeSpan.FromMilliseconds(500),
                CancellationToken.None
            );
}
