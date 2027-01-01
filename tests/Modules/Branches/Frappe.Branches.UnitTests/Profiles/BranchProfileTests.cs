using Frappe.Branches.Application.Profiles;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Profiles.Events;
using Frappe.Platform.Domain;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Profiles;

public sealed class BranchProfileTests
{
    private static readonly BranchLife Preparing = new(LaunchedAt: null, LastDay: null, ClosedForGoodAt: null);
    private static readonly BranchLife Working = new(Now, LastDay: null, ClosedForGoodAt: null);
    private static readonly PhoneNumber Phone = PhoneNumber.Create("+5491155550000").Value;

    [Test]
    public async Task NewProfile_HasTheLanguageOfItsBusiness_AndTellsNobody()
    {
        var id = BranchId.New();

        var profile = BranchProfile.Of(id, Spanish, [Tag("wifi"), Tag("patio"), Tag("wifi")]);

        await Assert.That((profile.Id, profile.Language)).IsEqualTo((id, Spanish));
        await Assert.That(Tags(profile)).IsEqualTo("wifi patio");
        await Assert.That((profile.Description, profile.IsReached)).IsEqualTo((null, false));
        await Assert.That(profile.Events()).IsEmpty();
    }

    [Test]
    public async Task SayingTheSameAgain_ChangesNothing_AndIsToldToNobody()
    {
        var profile = Profile();
        Must(profile.Edit(new() { Tags = [Tag("wifi"), Tag("patio"), Tag("wifi")] }, Working, Today, Now));
        ((IAggregateRoot)profile).ClearDomainEvents();

        Must(profile.Edit(new() { Language = Spanish, Tags = [Tag("wifi"), Tag("patio")] }, Working, Today, Now));
        Must(profile.Edit(new(), Working, Today, Now));

        await Assert.That(profile.Events()).IsEmpty();
        await Assert.That(Tags(profile)).IsEqualTo("wifi patio");
    }

    /// <summary>Whole, and with nothing of how to call it: that it changed is all that is told of a contact.</summary>
    [Test]
    public async Task EachField_ThatChanges_IsTold_OfABranchThatWorks_AndOfNoOther()
    {
        BranchProfileChanges[] changes =
        [
            new() { Language = Locale.Create("en").Value },
            new() { Description = Change<Description>.To(Description.Create("Un patio").Value) },
            new() { Tags = [Tag("wifi")] },
            new() { Contact = new() { Phone = Change<PhoneNumber>.To(Phone) } },
            new() { Contact = new() { Whatsapp = Change<PhoneNumber>.To(Phone) } },
            new() { Contact = new() { Email = Change<ContactEmail>.To(ContactEmail.Create("a@b.com").Value) } },
            new() { Contact = new() { Website = Change<Website>.To(Website.Create("https://b.com").Value) } },
            new() { Contact = new() { Instagram = Change<InstagramUser>.To(InstagramUser.Create("esquina").Value) } },
            new() { Contact = new() { Facebook = Change<FacebookUser>.To(FacebookUser.Create("esquina").Value) } },
            new() { Contact = new() { Tiktok = Change<TikTokUser>.To(TikTokUser.Create("esquina").Value) } },
            new() { Contact = new() { X = Change<XUser>.To(XUser.Create("esquina").Value) } },
        ];

        foreach (var (index, change) in changes.Index())
        {
            var (preparing, working) = (Profile(), Profile());
            Must(preparing.Edit(change, Preparing, Today, Now));
            Must(working.Edit(change, Working, Today, Now));

            await Assert.That(preparing.Events()).IsEmpty().Because($"change {index}");
            var told = (BranchProfileChanged)working.Events().Single();
            await Assert.That((told.BranchId, told.ChangedAt)).IsEqualTo((working.Id, Now));
            await Assert.That(told.Profile.Language).IsEqualTo(working.Language);
            await Assert.That(told.Profile.Tags.SequenceEqual(working.Tags)).IsTrue();
        }
    }

    /// <summary>Two things at once are told once, and what is not said stays.</summary>
    [Test]
    public async Task SeveralFieldsAtOnce_AreToldOnce_AndLeaveTheRest()
    {
        var profile = Profile();
        Must(
            profile.Edit(
                new()
                {
                    Description = Change<Description>.To(Description.Create("Un patio").Value),
                    Tags = [Tag("wifi")],
                },
                Preparing,
                Today,
                Now
            )
        );

        Must(
            profile.Edit(
                new()
                {
                    Tags = [Tag("patio")],
                    Contact = new() { Phone = Change<PhoneNumber>.To(Phone) },
                },
                Working,
                Today,
                Now
            )
        );

        await Assert.That(profile.Events()).Count().IsEqualTo(1);
        await Assert.That(Tags(profile)).IsEqualTo("patio");
        await Assert.That(profile.Description!.Original.Value).IsEqualTo("Un patio");
    }

    /// <summary>A person wrote it, so it is told. What a machine makes on its own is not.</summary>
    [Test]
    public async Task TranslationAPersonWrites_IsTold_AndTheSameAgainIsNot()
    {
        var english = Locale.Create("en").Value;
        var yard = TranslatableText.Create("A yard").Value;
        var profile = Profile();
        Must(
            profile.Edit(
                new() { Description = Change<Description>.To(Description.Create("Un patio").Value) },
                Preparing,
                Today,
                Now
            )
        );

        Must(profile.WriteTranslation(english, yard, Working, Today, Now));
        Must(profile.WriteTranslation(english, yard, Working, Today, Now));
        Must(profile.KeepTranslations([new(Locale.Create("fr").Value, "Une cour", profile.Description!.Fingerprint)]));

        await Assert.That(profile.Events()).Count().IsEqualTo(1);
        await Assert.That(profile.Description!.For(Locale.Create("fr").Value)).IsEqualTo("Une cour");
    }

    [Test]
    public async Task Contact_IsItsOwnFieldByField_AndGivenBackWhenItIsEmptied()
    {
        var profile = Profile();

        Must(profile.Edit(new() { Contact = new() { Phone = Change<PhoneNumber>.To(Phone) } }, Preparing, Today, Now));
        await Assert.That((profile.Phone, profile.Email, profile.IsReached)).IsEqualTo((Phone, null, true));

        Must(profile.Edit(new() { Contact = ContactChanges.InheritAll }, Preparing, Today, Now));
        await Assert.That((profile.Phone, profile.IsReached)).IsEqualTo((null, false));
    }

    /// <summary>Nobody calls a web page: only what somebody answers counts.</summary>
    [Test]
    public async Task Links_AreNoWayToReachIt()
    {
        var profile = Profile();

        Must(
            profile.Edit(
                new() { Contact = new() { X = Change<XUser>.To(XUser.Create("esquina").Value) } },
                Preparing,
                Today,
                Now
            )
        );

        await Assert.That(profile.IsReached).IsFalse();
    }

    /// <summary>Also when its last day passed and nobody wrote it down yet.</summary>
    [Test]
    public async Task ProfileOfABranchClosedForGood_IsOnlyLookedAt()
    {
        BranchLife[] closed =
        [
            new(Now, LastDay: null, ClosedForGoodAt: Now),
            new(Now, LastDay: Today.AddDays(-1), ClosedForGoodAt: null),
        ];

        foreach (var life in closed)
        {
            await Assert
                .That(Profile().Edit(new() { Tags = [Tag("wifi")] }, life, Today, Now).Error)
                .IsEqualTo(BranchErrors.ClosedForGood);
        }
    }

    [Test]
    public async Task BranchThatIsPutInService_TellsItsProfile()
    {
        var profile = Profile();

        profile.Launch(Now);

        await Assert.That(profile.Events().Single()).IsTypeOf<BranchProfileChanged>();
    }

    [Test]
    public async Task EventThatLeaves_CarriesPlainValues()
    {
        var profile = Profile();
        Must(profile.Edit(new() { Tags = [Tag("wifi")] }, Working, Today, Now));

        var left = new BranchProfileChangedPublisher().Map((BranchProfileChanged)profile.Events().Single());

        await Assert.That((left.BranchId, left.ChangedAt)).IsEqualTo((profile.Id.Value, Now));
        await Assert.That((left.Profile.Language, left.Profile.Tags.Single())).IsEqualTo(("es", "wifi"));
    }

    private static string Tags(BranchProfile profile) => string.Join(' ', profile.Tags.Select(tag => tag.Value));
}
