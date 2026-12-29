using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>What a branch tells of itself, and its translations.</summary>
public sealed class DescriptionTests
{
    private static readonly Locale English = Locale.Create("en").Value;
    private static readonly Locale French = Locale.Create("fr").Value;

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
        var branch = Told("Un patio con parra");
        Must(branch.WriteTranslation(English, Text("A yard"), Today, Now));

        Edit(branch, Description.Create("Una terraza").Value);
        var changed = branch.Description!;
        Edit(branch, description: null);

        await Assert.That((changed.Original.Value, changed.For(English))).IsEqualTo(("Una terraza", "A yard"));
        await Assert.That(branch.Description).IsNull();
    }

    [Test]
    public async Task WhatAMachineMade_IsKept_OnlyOfWhatItSaysNow()
    {
        var branch = Told("Un patio con parra");
        var old = branch.Description!.Fingerprint;
        Edit(branch, Description.Create("Una terraza").Value);

        Must(
            branch.KeepTranslations([
                new(English, "A yard", old),
                new(French, "Une terrasse", branch.Description!.Fingerprint),
            ])
        );

        await Assert.That(branch.Description!.For(English)).IsEqualTo("Una terraza");
        await Assert.That(branch.Description!.For(French)).IsEqualTo("Une terrasse");
    }

    [Test]
    public async Task BranchThatTellsNothing_HasNothingToTranslate()
    {
        var branch = Palermo();

        await Assert
            .That(branch.WriteTranslation(English, Text("A yard"), Today, Now).Error)
            .IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(branch.DeleteTranslation(English, Today, Now).Error).IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(branch.TurnOff([English], Today, Now).Error).IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(branch.KeepTranslations([]).Error).IsEqualTo(BranchErrors.NoDescription);
        await Assert.That(branch.Events()).IsEmpty();
    }

    [Test]
    public async Task Translations_OfOneClosedForGood_AreOnlyLookedAt()
    {
        var branch = InService();
        Edit(branch, Description.Create("Un patio").Value);
        Must(branch.Close(new("sold"), Today, Now));

        await Assert
            .That(branch.WriteTranslation(English, Text("A yard"), Today, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        await Assert.That(branch.TurnOff([English], Today, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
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

    private static Branch Told(string description)
    {
        var branch = Palermo();
        Edit(branch, Description.Create(description).Value);
        return branch;
    }

    private static void Edit(Branch branch, Description? description) =>
        Must(branch.Edit(new BranchChanges { Description = Change<Description>.To(description) }, Today, Now));
}
