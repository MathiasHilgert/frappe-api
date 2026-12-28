using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>
/// Juana owns a business with Martín. On the tenth somebody takes her account, and on the twentieth support gives it back.
/// </summary>
public sealed class UndoTakeoverTests
{
    private static readonly DateTimeOffset Start = BusinessBuilder.Now;
    private static readonly DateTimeOffset Taken = Start.AddDays(10);
    private static readonly DateTimeOffset GivenBack = Start.AddDays(20);
    private static readonly DateTimeOffset Now = Start.AddDays(21);

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());
    private readonly PersonId _thief = new(Guid.CreateVersion7());
    private readonly PersonId _friend = new(Guid.CreateVersion7());
    private readonly List<OwnershipTransfer> _transfers = [];

    [Test]
    public async Task HandedToTheThief_IsHersAgain_AndWhoeverCameInIsOut()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        HandOver(business, _juana, _thief, Taken.AddHours(1));
        BusinessBuilder.Must(business.RemoveOwner(_juana, _thief, Taken.AddHours(2)));
        Join(business, _thief, _friend, Now.AddHours(-1));
        Told(business);

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsEqualTo(_thief);
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief, _friend]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin]);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)new OwnerRestored(business.Id, _juana, Now),
                new OwnershipGivenBack(business.Id, _thief, _juana, Now),
                new OwnerExpelled(business.Id, _thief, Now),
                new OwnerExpelled(business.Id, _friend, Now),
            ]);
    }

    /// <summary>The thief may hand it to somebody who was there before: they had no part in it, and stay.</summary>
    [Test]
    public async Task HandedToAnOwnerOfBefore_TheyStay()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Taken);
        Told(business);

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsEqualTo(_martin);
        await Assert.That(undone.Value.Out).IsEmpty();
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
        await Assert.That(business.Owners).Count().IsEqualTo(2);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new OwnershipGivenBack(business.Id, _martin, _juana, Now)]);
    }

    /// <summary>What she decided once the account was hers again stays.</summary>
    [Test]
    public async Task NeverHandedOver_WhoeverCameInMeanwhileIsOut_AndWhoeverSheInvitedLaterStays()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, GivenBack);
        Join(business, _juana, _friend, GivenBack.AddTicks(10));
        var waiting = business
            .Invite(_juana, InvitedEmail.Create("other@example.com").Value, isOwner: false, GivenBack)
            .Value;

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsNull();
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
        await Assert.That(waiting.WaitsAt(Now)).IsFalse();
    }

    /// <summary>The thief sends the link, and whoever helps them waits until nobody looks.</summary>
    [Test]
    public async Task WhoeverWasLetInByTheThief_AndAcceptsLate_IsOut_AndWhoeverSheInvitedBeforeStays()
    {
        var business = WithTwo();
        var hers = Invite(business, _friend, Taken.AddTicks(-10));
        Accept(business, hers, _friend, Taken.AddHours(1));
        var stolen = Invite(business, _thief, GivenBack);
        Accept(business, stolen, _thief, GivenBack.AddMinutes(1));

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _friend]);
    }

    /// <summary>What she sent once the account was hers again still waits.</summary>
    [Test]
    public async Task NeverHandedOver_WhatSheSentLaterStillWaits()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        var hers = Invite(business, _friend, GivenBack.AddTicks(10));
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, GivenBack.AddTicks(10)));

        BusinessBuilder.Must(business.UndoTakeover(Stolen(), Now));

        await Assert.That(hers.WaitsAt(Now)).IsTrue();
        await Assert.That(business.TransferOffer!.PersonId).IsEqualTo(_martin);
    }

    [Test]
    public async Task WhatSheDidHerself_IsNotUndone()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Start);
        Told(business);

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_martin);
        await Assert.That(Told(business)).IsEmpty();
    }

    [Test]
    public async Task NobodyCameIn_ThereIsNothingToUndo()
    {
        var business = WithTwo();
        Join(business, _juana, _friend, Taken.AddTicks(-10));

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
    }

    /// <summary>Whoever had it from the thief lets somebody in once her account is hers, and gives it back by themselves.</summary>
    [Test]
    public async Task WhoeverWasLetInByWhoeverHadItFromTheThief_IsOut_AlsoWhenItCameBackByItself()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Taken);
        Join(business, _martin, _thief, GivenBack.AddHours(1));
        HandOver(business, _martin, _juana, GivenBack.AddHours(2));
        Join(business, _juana, _friend, GivenBack.AddHours(3));

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsNull();
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _friend]);
    }

    /// <summary>
    /// She got it back and passed it on before support did anything. It is of whoever has it now, and whoever came in because
    /// of the thief is out all the same.
    /// </summary>
    [Test]
    public async Task PassedOnByRightSince_StaysWithWhoeverHasIt_AndWhoeverCameInIsOut()
    {
        var business = WithTwo();
        Join(business, _juana, _friend, Start.AddDays(1));
        HandOver(business, _juana, _martin, Taken);
        Join(business, _martin, _thief, Taken.AddDays(1));
        HandOver(business, _martin, _juana, GivenBack.AddHours(1));
        HandOver(business, _juana, _friend, GivenBack.AddHours(2));
        BusinessBuilder.Must(business.OfferTransfer(_thief, _friend, GivenBack.AddHours(3)));
        Told(business);

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsNull();
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_friend);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _friend]);
        await Assert.That(business.TransferOffer).IsNull();
        await Assert.That(Told(business)).Contains(new OwnerExpelled(business.Id, _thief, Now));
    }

    /// <summary>She chose them herself once the account was hers. A business is never left with nobody in charge.</summary>
    [Test]
    public async Task PassedOnByRightToWhoeverTheThiefLetIn_StaysWithThem()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        Join(business, _juana, _friend, Taken);
        HandOver(business, _juana, _friend, GivenBack.AddHours(1));

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_friend);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _friend]);
    }

    /// <summary>It was always of Juana. Whoever took the account of Martín, who is one more owner, decided nothing here.</summary>
    [Test]
    public async Task OfAnotherWhoNeverPassedItOn_NothingIsUndone()
    {
        var business = WithTwo();
        Join(business, _juana, _friend, Taken.AddDays(1));
        var waiting = business
            .Invite(_juana, InvitedEmail.Create("other@example.com").Value, isOwner: false, Taken.AddDays(1))
            .Value;
        BusinessBuilder.Must(business.OfferTransfer(_friend, _juana, Taken.AddDays(2)));
        StolenAccount ofMartin = new(_martin, Taken, GivenBack, _juana, _transfers);

        var undone = business.UndoTakeover(ofMartin, Taken.AddDays(3));

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
        await Assert.That(waiting.WaitsAt(Taken.AddDays(3))).IsTrue();
        await Assert.That(business.TransferOffer).IsNotNull();
    }

    /// <summary>Support names a person who is not in the business, by mistake or because they left. Nobody else pays for it.</summary>
    [Test]
    public async Task OfSomebodyWhoIsNotInIt_NothingIsUndone()
    {
        var business = WithTwo();
        Join(business, _juana, _friend, Taken.AddDays(1));
        StolenAccount ofOutsider = new(_thief, Taken, GivenBack, _juana, _transfers);

        var undone = business.UndoTakeover(ofOutsider, Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _friend]);
    }

    /// <summary>It was of Martín, who had it from her, when somebody took her account.</summary>
    [Test]
    public async Task WhoeverAnotherPrimaryOwnerLetInMeanwhile_Stays()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Taken.AddDays(-1));
        Join(business, _martin, _friend, Taken.AddDays(1));
        HandOver(business, _martin, _juana, GivenBack.AddHours(1));

        var undone = business.UndoTakeover(Stolen(), Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
    }

    /// <summary>The thief hands it to one, who hands it to another: she never had a part in it.</summary>
    [Test]
    public async Task HandedOnByWhoeverHadItFromTheThief_IsHersAgain()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        HandOver(business, _juana, _thief, Taken.AddHours(1));
        HandOver(business, _thief, _martin, GivenBack.AddHours(1));
        Join(business, _martin, _friend, GivenBack.AddHours(2));
        var stolen = Stolen();

        var undone = business.UndoTakeover(stolen, Now);

        await Assert.That(stolen.HandedOver).IsSameReferenceAs(_transfers[0]);
        await Assert.That(undone.Value.PreviousOwnerId).IsEqualTo(_martin);
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief, _friend]);
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin]);
    }

    /// <summary>Two people lose their accounts, one after the other, and support undoes the second one first.</summary>
    [Test]
    public async Task TransferOfAnotherThatWasUndone_LeavesThingsAsTheyWereBeforeIt()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Taken);
        Join(business, _martin, _thief, Taken.AddDays(1));
        HandOver(business, _martin, _thief, Taken.AddDays(2));
        StolenAccount ofMartin = new(_martin, Taken.AddDays(1), Taken.AddDays(3), _juana, _transfers);
        var second = ofMartin.HandedOver!;
        BusinessBuilder.Must(business.UndoTakeover(ofMartin, Taken.AddDays(4)));
        second.Undo(Taken.AddDays(4));
        Join(business, _martin, _friend, Taken.AddDays(5));
        var stolen = Stolen();

        var undone = business.UndoTakeover(stolen, Now);

        await Assert.That(stolen.HandedOver).IsSameReferenceAs(_transfers[0]);
        await Assert.That(undone.Value.PreviousOwnerId).IsEqualTo(_martin);
        await Assert.That(undone.Value.Out).IsEquivalentTo([_friend]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
    }

    /// <summary>She offers it to whoever turns out to be of the thief. Whoever is out cannot be given the business.</summary>
    [Test]
    public async Task WhoeverIsOut_IsOfferedTheBusinessNoMore()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        BusinessBuilder.Must(business.OfferTransfer(_thief, _juana, GivenBack.AddHours(1)));

        BusinessBuilder.Must(business.UndoTakeover(Stolen(), Now));

        await Assert.That(business.TransferOffer).IsNull();
        await Assert.That(business.AcceptTransfer(_thief, Now).IsFailure).IsTrue();
    }

    private static List<IDomainEvent> Told(Business business)
    {
        List<IDomainEvent> told = [.. ((IAggregateRoot)business).DomainEvents];
        ((IAggregateRoot)business).ClearDomainEvents();
        return told;
    }

    private static void Join(Business business, PersonId by, PersonId person, DateTimeOffset at) =>
        Accept(business, business.Invite(by, AddressOf(person), isOwner: false, at).Value, person, at);

    private static void Accept(Business business, OwnerInvitation invitation, PersonId person, DateTimeOffset at) =>
        BusinessBuilder.Must(business.Accept(invitation.Id, person, AddressOf(person), at));

    private static InvitedEmail AddressOf(PersonId person) =>
        InvitedEmail.Create($"{person.Value:N}@example.com").Value;

    private void HandOver(Business business, PersonId from, PersonId to, DateTimeOffset at)
    {
        BusinessBuilder.Must(business.OfferTransfer(to, from, at));
        _transfers.Add(business.AcceptTransfer(to, at).Value);
    }

    private OwnerInvitation Invite(Business business, PersonId person, DateTimeOffset at) =>
        business.Invite(_juana, AddressOf(person), isOwner: false, at).Value;

    private StolenAccount Stolen() => new(_juana, Taken, GivenBack, _juana, _transfers);

    private Business WithTwo()
    {
        var business = Business.Create(BusinessId.New(), _juana, Start);
        Join(business, _juana, _martin, Start);
        return business;
    }
}
