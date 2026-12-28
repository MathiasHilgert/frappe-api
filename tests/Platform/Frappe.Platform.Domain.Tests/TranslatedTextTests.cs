namespace Frappe.Platform.Domain.Tests;

public sealed class TranslatedTextTests
{
    private static readonly Locale Spanish = Locale.Create("es").Value;
    private static readonly Locale English = Locale.Create("en").Value;
    private static readonly Locale Portuguese = Locale.Create("pt").Value;
    private static readonly Locale French = Locale.Create("fr").Value;

    [Test]
    [Arguments("es", "Entrada")]
    [Arguments("es-AR", "Entrada")]
    [Arguments("en", "Starter")]
    [Arguments("en-GB", "Starter")]
    [Arguments("fr", "Entrada")]
    public async Task For_ReturnsTheClosestTranslation_AndOtherwiseTheOriginal(string reader, string expected)
    {
        var text = ByMachine(Write("Entrada"), English, "Starter");

        await Assert.That(text.For(Locale.Create(reader).Value)).IsEqualTo(expected);
        await Assert
            .That(text.LanguageFor(Locale.Create(reader).Value))
            .IsEqualTo(expected is "Starter" ? English : Spanish);
    }

    [Test]
    public async Task For_PrefersTheOriginal_ToATranslationOfAMoreGeneralLanguage()
    {
        var argentine = TranslatedText.Write(Locale.Create("es-AR").Value, Text("Palta"), TranslationMode.Automatic);

        var text = argentine.TranslateByHand(Spanish, Text("Aguacate")).Value;

        await Assert.That(text.For(Locale.Create("es-AR").Value)).IsEqualTo("Palta");
        await Assert.That(text.For(Locale.Create("es-MX").Value)).IsEqualTo("Aguacate");
    }

    [Test]
    public async Task For_AnOriginalText_IsTheSameInEveryLanguage()
    {
        var text = Write("Le Petit Paris").TranslateByHand(English, Text("Little Paris")).Value;

        var original = Write("Le Petit Paris", TranslationMode.Original).Keeping(text);

        await Assert.That(original.For(English)).IsEqualTo("Le Petit Paris");
        await Assert.That(original.LanguageFor(English)).IsEqualTo(Spanish);
    }

    [Test]
    public async Task TranslateByHand_ToItsOwnLanguage_ReturnsSameLanguage()
    {
        var result = Write("Entrada").TranslateByHand(Spanish, Text("Otra"));

        await Assert.That(result.Error.Code).IsEqualTo(TranslatedText.SameLanguageCode);
    }

    [Test]
    public async Task Machine_NeverReplacesWhatAPersonWrote()
    {
        var text = Write("Entrada").TranslateByHand(English, Text("First course")).Value;

        var automatic = text.Accept(English, "Entrance", text.Fingerprint);
        var asked = text.AcceptAsked(English, "Entrance", text.Fingerprint);

        await Assert.That(automatic).IsEqualTo(text);
        await Assert.That(asked).IsEqualTo(text);
    }

    [Test]
    public async Task Person_ReplacesWhatAMachineWrote()
    {
        var text = ByMachine(Write("Entrada"), English, "Entrance").TranslateByHand(English, Text("Starter")).Value;

        await Assert.That(text.For(English)).IsEqualTo("Starter");
        await Assert.That(text.Translations[English].By).IsEqualTo(TranslationAuthor.Person);
    }

    [Test]
    public async Task Machine_ReplacesWhatAMachineWrote()
    {
        var text = ByMachine(ByMachine(Write("Entrada"), English, "Entrance"), English, "Starter");

        await Assert.That(text.For(English)).IsEqualTo("Starter");
        await Assert.That(text.Translations[English].By).IsEqualTo(TranslationAuthor.Machine);
    }

    [Test]
    public async Task Machine_IsIgnored_WhenTheOriginalIsAnotherSinceItWasAsked()
    {
        var asked = Write("Entrada");
        var now = Write("Entrada de la casa").Keeping(asked);

        await Assert.That(now.Accept(English, "Starter", asked.Fingerprint)).IsEqualTo(now);
        await Assert.That(now.AcceptAsked(English, "Starter", asked.Fingerprint)).IsEqualTo(now);
    }

    [Test]
    [Arguments("es", "Starter")]
    [Arguments("en", " ")]
    public async Task Machine_IsIgnored_WhenItSaysNothingToKeep(string language, string answer)
    {
        var text = Write("Entrada");

        await Assert.That(text.Accept(Locale.Create(language).Value, answer, text.Fingerprint).Translations).IsEmpty();
    }

    [Test]
    [Arguments(TranslationMode.Automatic, true, true)]
    [Arguments(TranslationMode.Manual, false, true)]
    [Arguments(TranslationMode.Original, false, false)]
    public async Task Mode_SaysWhichAnswersOfAMachineAreTaken(TranslationMode mode, bool onItsOwn, bool asked)
    {
        var text = Write("Entrada", mode);

        await Assert
            .That(text.Accept(English, "Starter", text.Fingerprint).Translations.ContainsKey(English))
            .IsEqualTo(onItsOwn);
        await Assert
            .That(text.AcceptAsked(English, "Starter", text.Fingerprint).Translations.ContainsKey(English))
            .IsEqualTo(asked);
    }

    [Test]
    public async Task Keeping_WhenTheOriginalChanges_KeepsAPersonsAsOutdated_AndDropsAMachines()
    {
        var before = ByMachine(Write("Entrada"), Portuguese, "Entrada PT")
            .TranslateByHand(English, Text("Starter"))
            .Value;

        var after = Write("Entrada de la casa").Keeping(before);

        await Assert.That(after.For(English)).IsEqualTo("Starter");
        await Assert.That(after.IsOutdated(English)).IsTrue();
        await Assert.That(after.For(Portuguese)).IsEqualTo("Entrada de la casa");
        await Assert.That(after.IsOutdated(Portuguese)).IsFalse();
    }

    [Test]
    public async Task Keeping_WhenOnlyTheModeChanges_KeepsEverythingAsItWas()
    {
        var before = ByMachine(Write("Entrada"), Portuguese, "Entrada PT")
            .TranslateByHand(English, Text("Starter"))
            .Value;

        var original = Write("Entrada", TranslationMode.Original).Keeping(before);
        var back = Write("Entrada").Keeping(original);

        await Assert.That(original.Mode).IsEqualTo(TranslationMode.Original);
        await Assert.That(back).IsEqualTo(before);
    }

    [Test]
    public async Task Keeping_WhenTheTextIsNowInALanguageItWasTranslatedTo_DropsThatTranslation()
    {
        var before = Write("Entrada").TranslateByHand(English, Text("Starter")).Value;

        var after = TranslatedText.Write(English, Text("Starter"), TranslationMode.Automatic).Keeping(before);

        await Assert.That(after.Translations).IsEmpty();
    }

    [Test]
    public async Task Keeping_PrefersWhatItAlreadyHas_ToWhatThereWasBefore()
    {
        var before = Write("Entrada").TranslateByHand(English, Text("Starter")).Value;
        var given = Write("Entrada").TranslateByHand(English, Text("First course")).Value;

        await Assert.That(given.Keeping(before)).IsEqualTo(given);
    }

    [Test]
    public async Task Keeping_WithNothingBefore_IsTheTextItself()
    {
        var text = Write("Entrada");

        await Assert.That(text.Keeping(before: null)).IsEqualTo(text);
    }

    [Test]
    public async Task TranslateByHand_OnceMore_IsNoLongerOutdated()
    {
        var before = Write("Entrada").TranslateByHand(English, Text("Starter")).Value;
        var changed = Write("Entrada de la casa").Keeping(before);

        var confirmed = changed.TranslateByHand(English, Text("Starter")).Value;

        await Assert.That(confirmed.IsOutdated(English)).IsFalse();
    }

    [Test]
    public async Task Without_ForgetsOneLanguage_AndAMachineMayWriteItAgain()
    {
        var text = Write("Entrada")
            .TranslateByHand(English, Text("Starter"))
            .Value.TranslateByHand(Portuguese, Text("Entrada PT"))
            .Value;

        var without = text.Without(English);

        await Assert.That(without.Translations.Keys).IsEquivalentTo([Portuguese]);
        await Assert.That(ByMachine(without, English, "First course").For(English)).IsEqualTo("First course");
        await Assert.That(without.Without(English)).IsEqualTo(without);
    }

    [Test]
    public async Task MissingFrom_IsWhatNobodyWroteYet()
    {
        Locale[] languages = [Spanish, English, Portuguese, Portuguese];
        var before = Write("Entrada").TranslateByHand(English, Text("Starter")).Value;
        var outdated = Write("Entrada de la casa").Keeping(before);
        var original = Write("Entrada", TranslationMode.Original);

        await Assert.That(Write("Entrada").MissingFrom(languages)).IsEquivalentTo([English, Portuguese]);
        await Assert.That(outdated.MissingFrom(languages)).IsEquivalentTo([Portuguese]);
        await Assert.That(original.MissingFrom(languages)).IsEmpty();
    }

    [Test]
    public async Task Fingerprint_IsOfTheTextAndItsLanguage()
    {
        var fingerprint = Write("Pie").Fingerprint;

        await Assert.That(Write("Pie", TranslationMode.Manual).Fingerprint).IsEqualTo(fingerprint);
        await Assert.That(TranslatedText.FingerprintOf(Spanish, Text("Pie"))).IsEqualTo(fingerprint);
        await Assert.That(Write("Pies").Fingerprint).IsNotEqualTo(fingerprint);
        await Assert.That(TranslatedText.FingerprintOf(English, Text("Pie"))).IsNotEqualTo(fingerprint);
    }

    [Test]
    public async Task LanguageTurnedOff_ReadsTheOriginal_AndIsAskedOfNoMachine()
    {
        var text = Off(ByMachine(Write("Entrada"), English, "Starter"), English, Portuguese);

        await Assert.That(text.For(Locale.Create("en-GB").Value)).IsEqualTo("Entrada");
        await Assert.That(text.LanguageFor(English)).IsEqualTo(Spanish);
        await Assert.That(text.MissingFrom([English, Portuguese, French])).IsEquivalentTo([French]);
        await Assert.That(text.Accept(Portuguese, "Entrada PT", text.Fingerprint)).IsEqualTo(text);
        await Assert.That(text.AcceptAsked(Portuguese, "Entrada PT", text.Fingerprint)).IsEqualTo(text);
    }

    [Test]
    public async Task RegionTurnedOff_ReadsTheOriginal_AndTheOtherOneIsNotTouched()
    {
        var brazil = Locale.Create("pt-BR").Value;
        var text = ByMachine(ByMachine(Write("Entrada"), Portuguese, "Entrada PT"), brazil, "Entrada BR");

        // Whoever turns Brazil off does not want Portugal's shown there instead.
        await Assert.That(Off(text, brazil).For(brazil)).IsEqualTo("Entrada");
        await Assert.That(Off(text, brazil).For(Portuguese)).IsEqualTo("Entrada PT");
        await Assert.That(Off(text, Portuguese).For(brazil)).IsEqualTo("Entrada BR");
        await Assert.That(Off(text, Portuguese).For(Locale.Create("pt-AO").Value)).IsEqualTo("Entrada");
    }

    /// <summary>Whoever reads it sees it where a person writes: it follows the same rules.</summary>
    [Test]
    [Arguments("Entrada", "Star\u202Eter", false)]
    [Arguments("Entrada", "Star\nter", false)]
    [Arguments("Entrada", "\u200D", false)]
    [Arguments("Entrada\nFría", "Cold\nstarter", true)]
    [Arguments("Entrada", "Entr\u00E9e\u00A0!", true)]
    public async Task WhatAMachineAnswers_IsTaken_OnlyWhenAPersonCouldHaveWrittenIt(
        string original,
        string answer,
        bool isTaken
    )
    {
        var text = Write(original);

        await Assert
            .That(text.Accept(English, answer, text.Fingerprint).Translations.ContainsKey(English))
            .IsEqualTo(isTaken);
        await Assert
            .That(text.AcceptAsked(English, answer, text.Fingerprint).Translations.ContainsKey(English))
            .IsEqualTo(isTaken);
    }

    [Test]
    public async Task LanguageTurnedOnAgain_ReadsWhatItAlreadyHad()
    {
        var text = Write("Entrada").TranslateByHand(English, Text("First course")).Value;

        await Assert.That(Off(Off(text, English))).IsEqualTo(text);
    }

    [Test]
    public async Task LanguageTurnedOff_StaysSo_WhenTheTextIsAnother()
    {
        var before = Off(Write("Entrada"), English);

        var after = Write("Entrada fría").Keeping(before);
        var written = TranslatedText.Write(English, Text("Starter"), TranslationMode.Automatic).Keeping(before);

        await Assert.That(after.TurnedOff).IsEquivalentTo([English]);
        // It is written in that language now: there is nothing to turn off.
        await Assert.That(written.TurnedOff).IsEmpty();
    }

    [Test]
    public async Task LanguageTurnedOff_TakesNoTranslation_AndTheOneOfTheTextIsNotTurnedOff()
    {
        var byHand = Off(Write("Entrada"), English).TranslateByHand(English, Text("Starter"));
        var itsOwn = Write("Entrada").TurningOff([Spanish]);

        await Assert.That(byHand.Error.Code).IsEqualTo(TranslatedText.TurnedOffCode);
        await Assert.That(itsOwn.Error.Code).IsEqualTo(TranslatedText.SameLanguageCode);
    }

    [Test]
    public async Task Fingerprint_NeverChanges_BecauseItIsStored()
    {
        await Assert.That(Write("Entrada").Fingerprint).IsEqualTo("2e97c6d92ba9c208");
    }

    [Test]
    public async Task Equals_ComparesEverythingItHolds_InAnyOrder()
    {
        var one = ByMachine(ByMachine(Write("Entrada"), English, "Starter"), Portuguese, "Entrada PT");
        var same = ByMachine(ByMachine(Write("Entrada"), Portuguese, "Entrada PT"), English, "Starter");

        TranslatedText[] others =
        [
            Write("Entrada"),
            Write("Entrada", TranslationMode.Manual).Keeping(one),
            ByMachine(one, English, "First course"),
            one.TranslateByHand(English, Text("Starter")).Value,
            one.Without(English),
            Off(one, English),
        ];

        await Assert.That(one).IsEqualTo(same);
        await Assert.That(one.GetHashCode()).IsEqualTo(same.GetHashCode());
        await Assert.That(others).DoesNotContain(one);
        await Assert.That(one.Equals(null)).IsFalse();
    }

    private static TranslatedText Write(string text, TranslationMode mode = TranslationMode.Automatic) =>
        TranslatedText.Write(Spanish, Text(text), mode);

    private static TranslatedText ByMachine(TranslatedText text, Locale to, string translation) =>
        text.Accept(to, translation, text.Fingerprint);

    private static TranslatedText Off(TranslatedText text, params Locale[] languages) =>
        text.TurningOff(languages).Value;

    private static TranslatableText Text(string value) => TranslatableText.Create(value).Value;
}
