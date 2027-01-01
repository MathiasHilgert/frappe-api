using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Profiles;

/// <summary>What a branch tells of itself, and its translations.</summary>
public sealed class DescriptionTests
{
    private static readonly Locale English = Locale.Create("en").Value;
    private static readonly Locale French = Locale.Create("fr").Value;
    private static readonly BranchLife Preparing = new(LaunchedAt: null, LastDay: null, ClosedForGoodAt: null);

    [Test]
    public async Task Description_IsPlainText_OfAThousandCharacters()
    {
        await Assert.That(Description.Create(" Un patio\ncon parra ").Value.Value).IsEqualTo("Un patio\ncon parra");
        await Assert.That(Description.Create(new string('a', 1_000)).IsSuccess).IsTrue();
        await Assert.That(Description.Create(new string('a', 1_001)).Error.Code).IsEqualTo(Description.TooLongCode);
        await Assert.That(Description.Create(" ").Error.Code).IsEqualTo(Description.BlankCode);
        await Assert.That(Description.Create("a\u0000b").Error.Code).IsEqualTo(Description.UnreadableCode);
    }

    /// <summary>Its translations are of what was written, and one a person wrote stays when that changes.</summary>
    [Test]
    public async Task Edition_WritesIt_KeepsWhatAPersonTranslated_AndTakesItAway()
    {
        var profile = Told("Un patio con parra");
        Must(profile.WriteTranslation(English, Text("A yard"), Preparing, Today, Now));

        Edit(profile, Description.Create("Una terraza").Value);
        var changed = profile.Description!;
        Edit(profile, description: null);

        await Assert.That((changed.Original.Value, changed.For(English))).IsEqualTo(("Una terraza", "A yard"));
        await Assert.That(profile.Description).IsNull();
    }

    [Test]
    public async Task WhatAMachineMade_IsKept_OnlyOfWhatItSaysNow()
    {
        var profile = Told("Un patio con parra");
        var old = profile.Description!.Fingerprint;
        Edit(profile, Description.Create("Una terraza").Value);

        Must(
            profile.KeepTranslations([
                new(English, "A yard", old),
                new(French, "Une terrasse", profile.Description!.Fingerprint),
            ])
        );

        await Assert.That(profile.Description!.For(English)).IsEqualTo("Una terraza");
        await Assert.That(profile.Description!.For(French)).IsEqualTo("Une terrasse");
    }

    [Test]
    public async Task BranchThatTellsNothing_HasNothingToTranslate()
    {
        var profile = Profile();

        await Assert
            .That(profile.WriteTranslation(English, Text("A yard"), Preparing, Today, Now).Error)
            .IsEqualTo(BranchErrors.NoDescription);
        await Assert
            .That(profile.DeleteTranslation(English, Preparing, Today, Now).Error)
            .IsEqualTo(BranchErrors.NoDescription);
        await Assert
            .That(profile.TurnOff([English], Preparing, Today, Now).Error)
            .IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(profile.KeepTranslations([]).Error).IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(profile.Events()).IsEmpty();
    }

    [Test]
    public async Task Translations_OfOneClosedForGood_AreOnlyLookedAt()
    {
        var profile = Told("Un patio");
        BranchLife closed = new(Now, LastDay: null, ClosedForGoodAt: Now);

        await Assert
            .That(profile.WriteTranslation(English, Text("A yard"), closed, Today, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(profile.TurnOff([English], closed, Today, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
    }

    [Test]
    public async Task Subject_IsOfOneBranch_AndOthersAreOfSomebodyElse()
    {
        var id = BranchId.New();

        await Assert.That(DescriptionSubject.Read(DescriptionSubject.Of(id))).IsEqualTo(id);
        await Assert.That(DescriptionSubject.Read($"businesses.profile.description:{id.Value:D}")).IsNull();
        await Assert.That(DescriptionSubject.Read("branches.branch.description:nobody")).IsNull();
    }

    private static TranslatableText Text(string value) => TranslatableText.Create(value).Value;

    private static BranchProfile Told(string description)
    {
        var profile = Profile();
        Edit(profile, Description.Create(description).Value);
        return profile;
    }

    private static void Edit(BranchProfile profile, Description? description) =>
        Must(
            profile.Edit(
                new BranchProfileChanges { Description = Change<Description>.To(description) },
                Preparing,
                Today,
                Now
            )
        );
}
