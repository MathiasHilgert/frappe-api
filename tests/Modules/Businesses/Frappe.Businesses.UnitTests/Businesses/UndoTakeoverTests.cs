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

    [Test]
    public async Task HandedToTheThief_IsHersAgain_AndWhoeverCameInIsOut()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Taken);
        HandOver(business, _juana, _thief, Taken.AddHours(1));
        BusinessBuilder.Must(business.RemoveOwner(_juana, _thief, Taken.AddHours(2)));
        Join(business, _thief, _friend, Now.AddHours(-1));
        Told(business);

        var undone = business.UndoTakeover(Stolen(handedOver: true), Now);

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

        var undone = business.UndoTakeover(Stolen(handedOver: true), Now);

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

        var undone = business.UndoTakeover(Stolen(handedOver: false), Now);

        await Assert.That(undone.Value.PreviousOwnerId).IsNull();
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
        await Assert.That(waiting.WaitsAt(Now)).IsFalse();
    }

    [Test]
    public async Task WhatSheDidHerself_IsNotUndone()
    {
        var business = WithTwo();
        HandOver(business, _juana, _martin, Start);
        Told(business);

        var undone = business.UndoTakeover(Stolen(handedOver: false), Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_martin);
        await Assert.That(Told(business)).IsEmpty();
    }

    [Test]
    public async Task NobodyCameIn_ThereIsNothingToUndo()
    {
        var business = WithTwo();
        Join(business, _juana, _friend, Taken.AddTicks(-10));

        var undone = business.UndoTakeover(Stolen(handedOver: false), Now);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(business.Owners).Count().IsEqualTo(3);
    }

    private static List<IDomainEvent> Told(Business business)
    {
        List<IDomainEvent> told = [.. ((IAggregateRoot)business).DomainEvents];
        ((IAggregateRoot)business).ClearDomainEvents();
        return told;
    }

    private static void Join(Business business, PersonId by, PersonId person, DateTimeOffset at)
    {
        var email = InvitedEmail.Create($"{person.Value:N}@example.com").Value;
        var invitation = business.Invite(by, email, isOwner: false, at).Value;
        BusinessBuilder.Must(business.Accept(invitation.Id, person, email, at));
    }

    private static void HandOver(Business business, PersonId from, PersonId to, DateTimeOffset at)
    {
        BusinessBuilder.Must(business.OfferTransfer(to, from, at));
        BusinessBuilder.Must(business.AcceptTransfer(to, at));
    }

    private StolenAccount Stolen(bool handedOver) => new(_juana, Taken, GivenBack, handedOver);

    private Business WithTwo()
    {
        var business = Business.Create(BusinessId.New(), _juana, Start);
        Join(business, _juana, _martin, Start);
        return business;
    }
}
