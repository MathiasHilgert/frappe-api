using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;
using TUnit.Assertions.Enums;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>
/// What becomes of the offer and the invitations when something else happens to the business, and in which order it is told:
/// what was over by itself is said to be over, and only the rest is cancelled.
/// </summary>
public sealed class WhatWaitsTests
{
    private static readonly DateTimeOffset Start = BusinessBuilder.Now;
    private static readonly DateTimeOffset Later = Start.AddDays(7);

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());
    private readonly PersonId _thief = new(Guid.CreateVersion7());
    private readonly PersonId _friend = new(Guid.CreateVersion7());

    [Test]
    public async Task Settling_TellsOfTheOffer_AndThenOfEachInvitation()
    {
        var business = WithTwo();
        var refused = Invite(business, "refused@example.com", Start);
        var expired = Invite(business, "expired@example.com", Start);
        Invite(business, "waits@example.com", Start.AddDays(1));
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start));
        BusinessBuilder.Must(business.RefuseLink(refused.Id, number: 1, Start));
        Told(business);

        business.Settle(Later);

        await AreTold(
            business,
            new OwnershipTransferExpired(business.Id, _martin, Later),
            new InvitationDeclined(business.Id, refused.Id, Later),
            new InvitationExpired(business.Id, expired.Id, Later)
        );
    }

    [Test]
    public async Task Closing_EndsWhatWasOver_AndCancelsTheRest()
    {
        var business = WithTwo();
        var (expired, waits) = OneOverAndOneThatWaits(business);

        BusinessBuilder.Must(business.Close(_juana, Later));

        await AreTold(
            business,
            new InvitationExpired(business.Id, expired.Id, Later),
            new OwnershipTransferWithdrawn(business.Id, _martin, Later),
            new InvitationCancelled(business.Id, waits.Id, Later),
            new BusinessClosed(business.Id, _juana, Later, Later.AddDays(30))
        );
    }

    [Test]
    public async Task Suspending_EndsWhatWasOver_AndCancelsTheRest()
    {
        var business = WithTwo();
        var (expired, waits) = OneOverAndOneThatWaits(business);

        BusinessBuilder.Must(business.Suspend(SuspensionReason.Misuse, Later));

        await AreTold(
            business,
            new InvitationExpired(business.Id, expired.Id, Later),
            new OwnershipTransferWithdrawn(business.Id, _martin, Later),
            new InvitationCancelled(business.Id, waits.Id, Later),
            new BusinessSuspended(business.Id, SuspensionReason.Misuse, Later)
        );
    }

    [Test]
    public async Task PassingItOn_EndsWhatWasOver_AndCancelsTheRest()
    {
        var business = WithTwo();
        var (expired, waits) = OneOverAndOneThatWaits(business);

        BusinessBuilder.Must(business.AcceptTransfer(_martin, Later));

        await AreTold(
            business,
            new InvitationExpired(business.Id, expired.Id, Later),
            new InvitationCancelled(business.Id, waits.Id, Later),
            new OwnershipTransferred(business.Id, _juana, _martin, Later)
        );
    }

    [Test]
    public async Task CancellingOne_IsTold_AndTheOthersStillWait()
    {
        var business = WithTwo();
        var cancelled = Invite(business, "cancelled@example.com", Start);
        var waits = Invite(business, "waits@example.com", Start);

        BusinessBuilder.Must(business.CancelInvitation(cancelled.Id, _juana, Start));

        await Assert.That(waits.WaitsAt(Start)).IsTrue();
        await AreTold(business, new InvitationCancelled(business.Id, cancelled.Id, Start));
    }

    [Test]
    public async Task Offering_EndsTheOfferThatWasOver()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start));
        Told(business);

        var offer = business.OfferTransfer(_martin, _juana, Later).Value;

        await AreTold(
            business,
            new OwnershipTransferExpired(business.Id, _martin, Later),
            new OwnershipTransferOffered(business.Id, offer.Id, _juana, _martin, Later, offer.ExpiresAt)
        );
    }

    [Test]
    public async Task ClosedBusiness_InvitesNobody()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Start));

        var invited = business.Invite(_juana, Email("late@example.com"), isOwner: false, Start);

        await Assert.That(invited.Error.Code).IsEqualTo(BusinessErrors.NotOpenCode);
    }

    /// <summary>First what waited, then whose the business is, and whoever is out at the end.</summary>
    [Test]
    public async Task UndoingATakeover_IsToldInOrder()
    {
        var (taken, now) = (Start.AddDays(10), Start.AddDays(21));
        var business = WithTwo();
        Join(business, _juana, _thief, taken);
        BusinessBuilder.Must(business.OfferTransfer(_thief, _juana, taken));
        var transfer = business.AcceptTransfer(_thief, taken).Value;
        BusinessBuilder.Must(business.RemoveOwner(_juana, _thief, taken));
        Join(business, _thief, _friend, taken);
        var expired = business.Invite(_thief, Email("expired@example.com"), isOwner: false, now.AddDays(-7)).Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _thief, now.AddDays(-1)));
        var waits = business.Invite(_thief, Email("waits@example.com"), isOwner: false, now.AddDays(-1)).Value;
        Told(business);

        var undone = business.UndoTakeover(new(_juana, taken, taken.AddDays(5), _thief, [transfer]), now);

        await Assert.That(undone.Value.PreviousOwnerId).IsEqualTo(_thief);
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief, _friend], CollectionOrdering.Matching);
        await AreTold(
            business,
            new InvitationExpired(business.Id, expired.Id, now),
            new OwnershipTransferWithdrawn(business.Id, _martin, now),
            new InvitationCancelled(business.Id, waits.Id, now),
            new OwnerRestored(business.Id, _juana, now),
            new OwnershipGivenBack(business.Id, _thief, _juana, now),
            new OwnerExpelled(business.Id, _thief, now),
            new OwnerExpelled(business.Id, _friend, now)
        );
    }

    /// <summary>
    /// The thief let somebody in, and she passed the business on by right once the account was hers. Whoever has it now is not
    /// who had it then.
    /// </summary>
    [Test]
    public async Task UndoingATakeover_KnowsWhoHadItThen_ThoughAnotherHasItNow()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Start.AddDays(1));
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start.AddDays(3)));
        var transfer = business.AcceptTransfer(_martin, Start.AddDays(3)).Value;

        var undone = business.UndoTakeover(
            new(_juana, Start.AddDays(1), Start.AddDays(2), _martin, [transfer]),
            Start.AddDays(4)
        );

        await Assert.That(undone.Value.PreviousOwnerId).IsNull();
        await Assert.That(undone.Value.Out).IsEquivalentTo([_thief]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_martin);
    }

    /// <summary>What was sent from the stolen account and nobody answered in time is over, and nobody took it back.</summary>
    [Test]
    public async Task UndoingATakeover_WhatWasOverByItself_IsNotCancelled()
    {
        var business = WithTwo();
        Join(business, _juana, _thief, Start);
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start));
        var expired = Invite(business, "expired@example.com", Start);

        BusinessBuilder.Must(business.UndoTakeover(new(_juana, Start.AddTicks(-1), Start, _juana, []), Later));

        await AreTold(
            business,
            new OwnershipTransferExpired(business.Id, _martin, Later),
            new InvitationExpired(business.Id, expired.Id, Later),
            new OwnerExpelled(business.Id, _martin, Later),
            new OwnerExpelled(business.Id, _thief, Later)
        );
    }

    [Test]
    public async Task NothingToUndo_TouchesNothing_AlsoWhatIsOver()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start));
        var expired = Invite(business, "expired@example.com", Start);

        var undone = business.UndoTakeover(new(_juana, Later, Later, _juana, []), Later);

        await Assert.That(undone.Error.Code).IsEqualTo(BusinessErrors.NothingToUndoCode);
        await Assert.That(expired.EndedAt).IsNull();
        await Assert.That(business.TransferOffer).IsNotNull();
        await AreTold(business);
    }

    private static InvitedEmail Email(string address) => InvitedEmail.Create(address).Value;

    private static async Task AreTold(Business business, params IDomainEvent[] expected) =>
        await Assert.That(Told(business)).IsEquivalentTo(expected, CollectionOrdering.Matching);

    private static List<IDomainEvent> Told(Business business)
    {
        List<IDomainEvent> told = [.. ((IAggregateRoot)business).DomainEvents];
        ((IAggregateRoot)business).ClearDomainEvents();
        return told;
    }

    private static void Join(Business business, PersonId by, PersonId person, DateTimeOffset at)
    {
        var email = Email($"{person.Value:N}@example.com");
        var invitation = business.Invite(by, email, isOwner: false, at).Value;
        BusinessBuilder.Must(business.Accept(invitation.Id, person, email, at));
    }

    /// <summary>One invitation that is over by then, and another one and an offer that are not.</summary>
    private (OwnerInvitation Expired, OwnerInvitation Waits) OneOverAndOneThatWaits(Business business)
    {
        var expired = Invite(business, "expired@example.com", Start);
        var waits = Invite(business, "waits@example.com", Start.AddDays(1));
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Start.AddDays(1)));
        Told(business);
        return (expired, waits);
    }

    private OwnerInvitation Invite(Business business, string address, DateTimeOffset at)
    {
        var invitation = business.Invite(_juana, Email(address), isOwner: false, at).Value;
        Told(business);
        return invitation;
    }

    private Business WithTwo()
    {
        var business = Business.Create(BusinessId.New(), _juana, Start);
        Join(business, _juana, _martin, Start);
        Told(business);
        return business;
    }
}
