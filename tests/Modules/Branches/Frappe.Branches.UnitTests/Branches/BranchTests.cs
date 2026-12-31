using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Branches.Events;
using Frappe.Branches.Domain.Places;
using static Frappe.Branches.UnitTests.BranchBuilder;

namespace Frappe.Branches.UnitTests.Branches;

public sealed class BranchTests
{
    [Test]
    public async Task NewBranch_IsInPreparation_WithWhatItsTypeAndItsCitySay()
    {
        var id = BranchId.New();

        var branch = Branch.Create(id, Draft(), Now);

        await Assert.That(branch.Life.State).IsEqualTo(BranchState.InPreparation);
        await Assert.That(branch.Offers.SequenceEqual([Service.EatIn, Service.Pickup])).IsTrue();
        await Assert
            .That((branch.Country.Value, branch.Currency.Value, branch.Locality.Value))
            .IsEqualTo(("AR", "ARS", "AR-02000010"));
        await Assert.That((branch.IsAddressPublic, branch.Language)).IsEqualTo((true, Spanish));
        await Assert.That(branch.Tags).IsEmpty();
        await Assert.That(branch.Events().Single()).IsEqualTo(new BranchCreated(id, Now));
    }

    [Test]
    public async Task Edit_ChangesWhatIsSaid_AndLeavesTheRest()
    {
        var branch = Palermo();

        Must(branch.Edit(new() { Name = Name("Córdoba"), Offers = [Service.Delivery] }, Today, Now));

        await Assert.That((branch.Name.Value, branch.FoldedName)).IsEqualTo(("Córdoba", "cordoba"));
        await Assert.That(branch.Offers.Single()).IsEqualTo(Service.Delivery);
        await Assert.That((branch.Type.Value, branch.Currency.Value)).IsEqualTo(("dining_room", "ARS"));
        await Assert.That(branch.Events()).IsEmpty();
    }

    /// <summary>
    /// What it offers, and whether its address is shown, are of the owner: the type only proposed them.
    /// </summary>
    [Test]
    public async Task AnotherType_ChangesNothingElse()
    {
        var branch = Palermo();

        Must(branch.Edit(new() { Type = Type("delivery_kitchen") }, Today, Now));

        await Assert.That(branch.Type.Value).IsEqualTo("delivery_kitchen");
        await Assert.That(branch.Offers.SequenceEqual([Service.EatIn, Service.Pickup])).IsTrue();
        await Assert.That(branch.IsAddressPublic).IsTrue();
    }

    [Test]
    public async Task SayingTheSameAgain_ChangesNothing_AndIsToldToNobody()
    {
        var branch = Palermo();
        Must(branch.Edit(new() { Tags = [Tag("wifi"), Tag("patio"), Tag("wifi")] }, Today, Now));
        ((Platform.Domain.IAggregateRoot)branch).ClearDomainEvents();

        Must(
            branch.Edit(
                new()
                {
                    Name = Name("Palermo"),
                    Type = Type("dining_room"),
                    Offers = [Service.Pickup, Service.EatIn],
                    Currency = new CurrencyCode("ARS"),
                    Language = Spanish,
                    Tags = [Tag("wifi"), Tag("patio")],
                },
                Today,
                Now
            )
        );
        Must(branch.Edit(new(), Today, Now));

        await Assert.That(branch.Events()).IsEmpty();
        await Assert.That(string.Join(' ', branch.Tags.Select(tag => tag.Value))).IsEqualTo("wifi patio");
    }

    [Test]
    public async Task EachField_ThatChanges_IsTold()
    {
        BranchChanges[] changes =
        [
            new() { Name = Name("Belgrano") },
            new() { Type = Type("stand") },
            new() { Offers = [Service.Delivery] },
            new() { Currency = new CurrencyCode("USD") },
            new() { Language = Platform.Domain.Locale.Create("en").Value },
            new() { Tags = [Tag("wifi")] },
        ];

        foreach (var change in changes)
        {
            var branch = InService();
            Must(branch.Edit(change, Today, Now));
            await Assert.That(branch.Events()).Count().IsEqualTo(1).Because(change.ToString());
        }
    }

    [Test]
    public async Task Deleting_IsTold()
    {
        var branch = Palermo();

        Must(branch.Delete(Now));

        await Assert.That(branch.Events().Single()).IsEqualTo(new BranchDeleted(branch.Id, Now));
    }

    [Test]
    public async Task BranchThatWorkedOnce_IsNotDeleted()
    {
        var branch = InService();

        await Assert.That(branch.Delete(Now).Error).IsEqualTo(BranchErrors.WasInService);
        await Assert.That(branch.Events()).IsEmpty();
    }

    /// <summary>
    /// What it was stays as it was. Hiding where it is may be somebody's home, so that is always allowed.
    /// </summary>
    [Test]
    public async Task BranchClosedForGood_IsOnlyLookedAt_AndMayBeHidden()
    {
        var branch = InService();
        typeof(Branch).GetProperty(nameof(Branch.ClosedForGoodAt))!.SetValue(branch, Now);

        await Assert
            .That(branch.Edit(new() { Name = Name("Otra") }, Today, Now).Error)
            .IsEqualTo(BranchErrors.ClosedForGood);
        branch.HideAddress(Now);
        await Assert.That(branch.IsAddressPublic).IsFalse();
        await Assert.That(branch.PublishAddress(Today, Now).Error).IsEqualTo(BranchErrors.ClosedForGood);
    }

    [Test]
    public async Task BranchInService_ServesInSomeWay()
    {
        var branch = InService();

        await Assert
            .That(branch.Edit(new() { Offers = [] }, Today, Now).Error)
            .IsEqualTo(BranchErrors.RequiredInService);
        await Assert.That(branch.Edit(new() { Offers = [Service.Delivery] }, Today, Now).IsSuccess).IsTrue();
        await Assert.That(branch.Offers.Single()).IsEqualTo(Service.Delivery);
    }

    [Test]
    [Arguments(false, false, false, false, false, "Address Hours Contact Offers")]
    [Arguments(false, true, true, true, true, "")]
    [Arguments(true, false, false, true, true, "Stops")]
    [Arguments(true, false, true, false, true, "Contact")]
    [Arguments(false, true, false, true, true, "Hours")]
    public async Task WhatItLacks_IsToldAtOnce(
        bool hasStops,
        bool hasAddress,
        bool opensSometime,
        bool hasContact,
        bool servesSomehow,
        string missing
    )
    {
        Readiness readiness = new(hasStops, hasAddress, opensSometime, hasContact, servesSomehow);

        await Assert.That(string.Join(' ', readiness.Missing)).IsEqualTo(missing);
    }
}
