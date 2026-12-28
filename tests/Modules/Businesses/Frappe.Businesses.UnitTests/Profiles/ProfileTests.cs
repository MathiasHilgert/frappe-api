using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Profiles.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class ProfileTests
{
    private static readonly Locale English = Locale.Create("en").Value;
    private static readonly Locale French = Locale.Create("fr").Value;

    private readonly Profile _profile = BusinessBuilder.Profile(BusinessId.New());

    [Test]
    public async Task Edit_ChangesWhatIsSaid_AndLeavesTheRest()
    {
        BusinessBuilder.Must(
            _profile.Edit(
                new()
                {
                    Phrase = Change<Phrase>.To(Phrase.Create("Sobremesas largas").Value),
                    Contact = new() { Phone = Change<PhoneNumber>.To(PhoneNumber.Create("+5491155550000").Value) },
                },
                BusinessBuilder.Now
            )
        );

        await Assert.That(_profile.Phrase!.Original.Value).IsEqualTo("Sobremesas largas");
        await Assert.That(_profile.Phone!.Value).IsEqualTo("+5491155550000");
        await Assert.That(_profile.Name.Value).IsEqualTo("La Esquina");
        await Assert.That(_profile.MainType).IsEqualTo(BusinessBuilder.Type("restaurant"));
        await Assert.That(_profile.OtherTypes).Count().IsEqualTo(1);
        await Assert.That(_profile.DomainEvents.OfType<ProfileChanged>()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Edit_TakesAwayWhatMayBeEmpty()
    {
        Say("Sobremesas largas");

        BusinessBuilder.Must(_profile.Edit(new() { Phrase = Change<Phrase>.To(null) }, BusinessBuilder.Now));

        await Assert.That(_profile.Phrase).IsNull();
    }

    [Test]
    public async Task Edit_ThatSaysTheSame_ChangesNothing()
    {
        Say("Sobremesas largas");
        var told = _profile.DomainEvents.Count;

        BusinessBuilder.Must(
            _profile.Edit(
                new()
                {
                    Name = BusinessName.Create("La Esquina").Value,
                    MainType = BusinessBuilder.Type("restaurant"),
                    OtherTypes = [BusinessBuilder.Type("bar")],
                    Phrase = Change<Phrase>.To(Phrase.Create("Sobremesas largas").Value),
                },
                BusinessBuilder.Now
            )
        );

        await Assert.That(_profile.DomainEvents.Count).IsEqualTo(told);
    }

    /// <summary>The types that are sent and the ones that stay are judged together.</summary>
    [Test]
    public async Task Edit_ThatLeavesATypeTwice_IsRefused_AndChangesNothing()
    {
        var refused = _profile.Edit(
            new() { MainType = BusinessBuilder.Type("bar"), Name = BusinessName.Create("Otra").Value },
            BusinessBuilder.Now
        );

        await Assert.That(refused.Error.FieldErrors.Single().Field).IsEqualTo("otherTypes");
        await Assert.That(refused.Error.FieldErrors.Single().Code).IsEqualTo(TypesChosen.RepeatedCode);
        await Assert.That(_profile.Name.Value).IsEqualTo("La Esquina");
    }

    /// <summary>Nobody knows whether what was written before is in the old language or was in the new one all along.</summary>
    [Test]
    public async Task NewLanguage_IsTheOneOfWhatIsWrittenFromThenOn()
    {
        Say("Sobremesas largas");

        BusinessBuilder.Must(_profile.Edit(new() { Language = English }, BusinessBuilder.Now));
        var before = _profile.Phrase!.Language;
        Say("Long dinners");

        await Assert.That(before).IsEqualTo(BusinessBuilder.Spanish);
        await Assert.That(_profile.Phrase!.Language).IsEqualTo(English);
    }

    [Test]
    public async Task TranslationByHand_StaysWhenTheTextChanges_AndTheOneOfAMachineGoes()
    {
        Say("Sobremesas largas");
        BusinessBuilder.Must(
            _profile.WriteTranslation(ProfileText.Phrase, English, Text("Long dinners"), BusinessBuilder.Now)
        );
        BusinessBuilder.Must(
            _profile.KeepTranslations(ProfileText.Phrase, [new(French, "Longs dîners", _profile.Phrase!.Fingerprint)])
        );

        Say("Mesas llenas");

        await Assert.That(_profile.Phrase!.Translations.Keys).IsEquivalentTo([English]);
        await Assert.That(_profile.Phrase.IsOutdated(English)).IsTrue();
    }

    [Test]
    public async Task MachineTranslation_IsKept_AndNobodyIsTold()
    {
        Say("Sobremesas largas");
        var told = _profile.DomainEvents.Count;

        BusinessBuilder.Must(
            _profile.KeepTranslations(ProfileText.Phrase, [new(English, "Long dinners", _profile.Phrase!.Fingerprint)])
        );

        await Assert.That(_profile.Phrase!.For(English)).IsEqualTo("Long dinners");
        await Assert.That(_profile.DomainEvents.Count).IsEqualTo(told);
    }

    [Test]
    public async Task LanguagesNobodyReads_AreNamedByTheirPlace_AndNoneIsNoMistake()
    {
        var unread = ProfileErrors.UnreadLanguages([English, French], language => language == English);

        await Assert.That(unread!.FieldErrors.Single().Field).IsEqualTo("turnedOff[1]");
        await Assert.That(ProfileErrors.UnreadLanguages([English, French], _ => true)).IsNull();
    }

    /// <summary>It is shown in the place of the text it translates.</summary>
    [Test]
    [Arguments(0, 80, Phrase.TooLongCode)]
    [Arguments(1, 1000, Description.TooLongCode)]
    public async Task Translation_FollowsTheRulesOfItsText(int text, int longest, string code)
    {
        var which = (ProfileText)text;

        await Assert.That(which.Translation(new('a', longest)).IsSuccess).IsTrue();
        await Assert.That(which.Translation(new('a', longest + 1)).Error.Code).IsEqualTo(code);
    }

    [Test]
    public async Task LanguageOfOneText_IsTurnedOff_AndTheOtherTextKeepsIt()
    {
        Say("Sobremesas largas");
        BusinessBuilder.Must(
            _profile.Edit(
                new() { Description = Change<Description>.To(Description.Create("Una casa de comidas").Value) },
                BusinessBuilder.Now
            )
        );

        BusinessBuilder.Must(_profile.TurnOff(ProfileText.Phrase, [French], BusinessBuilder.Now));

        await Assert.That(_profile.Phrase!.TurnedOff).IsEquivalentTo([French]);
        await Assert.That(_profile.Description!.TurnedOff).IsEmpty();
    }

    [Test]
    public async Task TextThatIsNotWritten_HasNothingToTranslate()
    {
        var written = _profile.WriteTranslation(ProfileText.Phrase, English, Text("Long"), BusinessBuilder.Now);
        var deleted = _profile.DeleteTranslation(ProfileText.Description, English, BusinessBuilder.Now);
        var turned = _profile.TurnOff(ProfileText.Phrase, [English], BusinessBuilder.Now);
        var kept = _profile.KeepTranslations(ProfileText.Phrase, []);

        foreach (var refused in new[] { written, deleted, turned, kept })
            await Assert.That(refused.Error).IsEqualTo(ProfileErrors.NoText);
    }

    private static TranslatableText Text(string value) => TranslatableText.Create(value).Value;

    private void Say(string phrase) =>
        BusinessBuilder.Must(
            _profile.Edit(new() { Phrase = Change<Phrase>.To(Phrase.Create(phrase).Value) }, BusinessBuilder.Now)
        );
}
