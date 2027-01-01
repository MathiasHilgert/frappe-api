using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Profiles.EditProfile;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.UnitTests.Fakes;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Businesses.UnitTests.Profiles;

public sealed class EditProfileHandlerTests
{
    private readonly Profile _profile = BusinessBuilder.Profile(BusinessId.New());
    private readonly FakeBusinesses _businesses = new();
    private readonly FakeTranslations _translations = new();
    private readonly FakeSurroundings _around = new();
    private readonly FakeCache _cache = new();

    public EditProfileHandlerTests() => _businesses.Profiles.Add(_profile);

    [Test]
    public async Task Name_IsAlsoTheOneOfTheCard_AndNothingIsTranslated()
    {
        var edited = await EditAsync(new() { Name = BusinessName.Create("La Nueva").Value });

        await Assert.That(edited.IsSuccess).IsTrue();
        await Assert.That(_businesses.Cards.Single()).IsEqualTo("La Nueva");
        await Assert.That(_translations.Asked).IsEmpty();
        await Assert.That(_cache.Forgotten).IsEmpty();
    }

    [Test]
    public async Task TextThatChanges_IsAskedAgain_AndTheOtherOneIsNot()
    {
        BusinessBuilder.Must(
            await EditAsync(new() { Phrase = Say("Sobremesas largas"), Description = Tell("Una casa") })
        );
        _translations.Asked.Clear();

        BusinessBuilder.Must(await EditAsync(new() { Phrase = Say("Mesas llenas"), Description = Tell("Una casa") }));

        await Assert.That(_translations.Asked.Single().Texts.Single().Text).IsEqualTo("Mesas llenas");
    }

    /// <summary>What waits for it would be paid for, and nobody would read it. What it said does not travel again.</summary>
    [Test]
    public async Task TextThatIsTakenAway_WithdrawsWhatWaitsForIt()
    {
        BusinessBuilder.Must(await EditAsync(new() { Phrase = Say("Sobremesas largas") }));
        _translations.Asked.Clear();

        BusinessBuilder.Must(await EditAsync(new() { Phrase = Change<Phrase>.To(null) }));

        await Assert.That(_translations.Asked.Single().TargetLanguages!).IsEmpty();
        await Assert.That(_translations.Asked.Single().Texts).IsEmpty();
        await Assert.That(_translations.Types.NamesAsked).IsEqualTo(1);
    }

    [Test]
    public async Task TwoTexts_AreAskedWithTheTypesReadOnce()
    {
        BusinessBuilder.Must(await EditAsync(new() { Phrase = Say("Sobremesas"), Description = Tell("Una casa") }));

        await Assert.That(_translations.Asked).Count().IsEqualTo(2);
        await Assert.That(_translations.Types.NamesAsked).IsEqualTo(1);
    }

    [Test]
    public async Task NewLanguage_IsTheOneItIsSpokenToInNow()
    {
        BusinessBuilder.Must(await EditAsync(new() { Language = Locale.Create("en").Value }));

        await Assert.That(_cache.Forgotten).Count().IsEqualTo(1);
        await Assert.That(_profile.Language.Value).IsEqualTo("en");
    }

    [Test]
    public async Task TypeOrLanguageNobodyOffers_IsRefused_AndNothingChanges()
    {
        var type = await EditAsync(new() { MainType = BusinessBuilder.Type("spaceship") });
        var other = await EditAsync(
            new() { OtherTypes = [BusinessBuilder.Type("cafe"), BusinessBuilder.Type("moon")] }
        );
        var language = await EditAsync(new() { Language = Locale.Create("tlh").Value });

        await Assert.That(type.Error.FieldErrors.Single().Field).IsEqualTo("mainType");
        await Assert.That(other.Error.FieldErrors.Single().Field).IsEqualTo("otherTypes[1]");
        await Assert.That(language.Error.FieldErrors.Single().Code).IsEqualTo(ProfileErrors.UnknownLanguageCode);
        await Assert.That(_profile.DomainEvents).IsEmpty();
    }

    /// <summary>Nobody can choose it any more, and whoever had it goes on having it.</summary>
    [Test]
    public async Task TypeThatIsNoLongerOffered_StaysWithWhoeverHadIt()
    {
        BusinessBuilder.Must(
            _profile.Edit(new() { MainType = BusinessBuilder.Type("tea_house") }, BusinessBuilder.Now)
        );

        var kept = await EditAsync(
            new() { MainType = BusinessBuilder.Type("tea_house"), OtherTypes = [BusinessBuilder.Type("cafe")] }
        );

        await Assert.That(kept.IsSuccess).IsTrue();
    }

    [Test]
    public async Task ProfileThatIsNotThere_IsNotFound()
    {
        _businesses.Profiles.Clear();

        await Assert.That((await EditAsync(new())).Error).IsEqualTo(BusinessErrors.NotFound);
    }

    private static Change<Phrase> Say(string phrase) => Change<Phrase>.To(Phrase.Create(phrase).Value);

    private static Change<Description> Tell(string description) =>
        Change<Description>.To(Description.Create(description).Value);

    private ValueTask<Result> EditAsync(ProfileChanges changes)
    {
        TestPrincipal caller = new(
            PrincipalKind.User,
            Guid.CreateVersion7().ToString("D"),
            new(_profile.Id.Value),
            new HashSet<string>(StringComparer.Ordinal)
        );
        CacheKeys keys = new(caller, _around);
        EditProfileHandler handler = new(
            _businesses,
            new ProfileChoices(new BusinessTypeCatalogue(new FakeBusinessTypes(), _cache, keys, _around), _around),
            new BusinessLanguage(_around, _around, _around, _cache, keys),
            _translations.Translator,
            new LogoKeeper(new SentMessages()),
            caller,
            new FakeTimeProvider(BusinessBuilder.Now)
        );
        return handler.Handle(new(changes), CancellationToken.None);
    }
}
