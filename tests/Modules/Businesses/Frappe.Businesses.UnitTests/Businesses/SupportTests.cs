using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>What whoever runs the platform does to a business.</summary>
public sealed class SupportTests
{
    private static readonly DateTimeOffset Now = BusinessBuilder.Now;

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());

    [Test]
    public async Task Suspending_CancelsWhatWaited_AndKeepsWhy()
    {
        var business = WithTwo();
        var invitation = business
            .Invite(_juana, InvitedEmail.Create("late@example.com").Value, isOwner: false, Now)
            .Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);

        BusinessBuilder.Must(business.Suspend(SuspensionReason.Identity, Now));

        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Suspended);
        await Assert.That(business.SuspensionReason).IsEqualTo(SuspensionReason.Identity);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)new OwnershipTransferWithdrawn(business.Id, _martin, Now),
                new InvitationCancelled(business.Id, invitation.Id, Now),
                new BusinessSuspended(business.Id, SuspensionReason.Identity, Now),
            ]);
        await Assert
            .That(business.Suspend(SuspensionReason.Review, Now).Error.Code)
            .IsEqualTo(BusinessErrors.AlreadySuspendedCode);
        await Assert.That(business.SuspensionReason).IsEqualTo(SuspensionReason.Identity);
    }

    /// <summary>Closing it is of its owner, and stopping it is of support: each one goes on without the other.</summary>
    [Test]
    public async Task ReinstatedWhileItCloses_IsStillClosing()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));
        BusinessBuilder.Must(business.Suspend(SuspensionReason.Security, Now));
        Told(business);

        BusinessBuilder.Must(business.Reinstate(Now));

        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Closing);
        await Assert.That(business.SuspensionReason).IsNull();
        await Assert.That(Told(business)).IsEquivalentTo([(IDomainEvent)new BusinessReinstated(business.Id, Now)]);
        await Assert.That(business.Reinstate(Now).Error.Code).IsEqualTo(BusinessErrors.NotSuspendedCode);
    }

    [Test]
    public async Task Recovered_IsOpenAsItWas_AndMayBeClosedAgain()
    {
        var business = WithTwo();
        await Assert.That(business.Recover(Now).Error.Code).IsEqualTo(BusinessErrors.NotArchivedCode);
        BusinessBuilder.Must(business.Close(_juana, Now));
        var end = Now.AddDays(30);
        await Assert.That(business.Recover(Now).Error.Code).IsEqualTo(BusinessErrors.NotArchivedCode);
        business.Settle(end);
        Told(business);

        BusinessBuilder.Must(business.Recover(end));

        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Open);
        await Assert.That(business.Owners).Count().IsEqualTo(2);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new BusinessReopened(business.Id, ReopenedBy: null, end)]);
        await Assert.That(business.Close(_juana, end).Value).IsEqualTo(end.AddDays(30));
    }

    /// <summary>It would come back stopped, and nobody would be told.</summary>
    [Test]
    public async Task ArchivedOne_IsNotSuspended_AndIsReinstatedBeforeItIsRecovered()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Suspend(SuspensionReason.Misuse, Now));
        BusinessBuilder.Must(business.Close(_juana, Now));
        business.Settle(Now.AddDays(30));

        await Assert.That(business.Recover(Now).Error.Code).IsEqualTo(BusinessErrors.SuspendedCode);
        BusinessBuilder.Must(business.Reinstate(Now));
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Archived);
        await Assert
            .That(business.Suspend(SuspensionReason.Misuse, Now).Error.Code)
            .IsEqualTo(BusinessErrors.ArchivedCode);
        BusinessBuilder.Must(business.Recover(Now));
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Open);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Erased_LeavesNobody_AndDoesNotComeBack(bool isArchived)
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Invite(_juana, InvitedEmail.Create("a@example.com").Value, isOwner: false, Now));
        await Assert.That(business.Erase(Now).Error.Code).IsEqualTo(BusinessErrors.NotClosedCode);
        BusinessBuilder.Must(business.Suspend(SuspensionReason.Misuse, Now));
        BusinessBuilder.Must(business.Close(_juana, Now));
        if (isArchived)
            business.Settle(Now.AddDays(30));
        Told(business);

        BusinessBuilder.Must(business.Erase(Now));

        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Erased);
        await Assert.That(business.PrimaryOwnerId).IsNull();
        await Assert.That(business.Owners).IsEmpty();
        await Assert.That(business.Invitations).IsEmpty();
        await Assert.That(business.SuspensionReason).IsNull();
        await Assert.That(Told(business)).IsEquivalentTo([(IDomainEvent)new BusinessErased(business.Id, Now)]);
        await Assert.That(business.Erase(Now).Error.Code).IsEqualTo(BusinessErrors.ErasedCode);
        await Assert.That(business.Recover(Now).Error.Code).IsEqualTo(BusinessErrors.ErasedCode);
        await Assert
            .That(business.Suspend(SuspensionReason.Misuse, Now).Error.Code)
            .IsEqualTo(BusinessErrors.ErasedCode);
        await Assert
            .That(business.UndoTakeover(new(_juana, Now, Now, HandedOver: true), Now).Error.Code)
            .IsEqualTo(BusinessErrors.ErasedCode);
    }

    /// <summary>Whoever had a stolen account left links around. They are good for nothing, and the clock says so.</summary>
    [Test]
    public async Task CutShort_NobodyComesInByWhatWaited()
    {
        var business = WithTwo();
        var email = InvitedEmail.Create("thief@example.com").Value;
        var invitation = business.Invite(_juana, email, isOwner: false, Now).Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);
        var later = Now.AddHours(1);

        business.CutShort(Now, later);

        await Assert.That(Told(business)).IsEmpty();
        await Assert
            .That(business.Accept(invitation.Id, new(Guid.CreateVersion7()), email, later).Error.Code)
            .IsEqualTo(OwnerInvitationErrors.NotFoundCode);
        await Assert.That(business.AcceptTransfer(_martin, later).IsFailure).IsTrue();
        business.Settle(later);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)new OwnershipTransferExpired(business.Id, _martin, later),
                new InvitationExpired(business.Id, invitation.Id, later),
            ]);
    }

    /// <summary>It is heard of late, and she has been at work since.</summary>
    [Test]
    public async Task CutShort_WhatSheSentSinceStillWaits()
    {
        var business = WithTwo();
        var email = InvitedEmail.Create("friend@example.com").Value;
        var later = Now.AddHours(1);
        var invitation = business.Invite(_juana, email, isOwner: false, later).Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, later));

        business.CutShort(later.AddTicks(-10), later);

        await Assert.That(invitation.WaitsAt(later)).IsTrue();
        BusinessBuilder.Must(business.AcceptTransfer(_martin, later));
    }

    private static List<IDomainEvent> Told(Business business)
    {
        List<IDomainEvent> told = [.. ((IAggregateRoot)business).DomainEvents];
        ((IAggregateRoot)business).ClearDomainEvents();
        return told;
    }

    private Business WithTwo()
    {
        var business = Business.Create(BusinessId.New(), _juana, Now);
        var email = InvitedEmail.Create("martin@example.com").Value;
        var invitation = business.Invite(_juana, email, isOwner: false, Now).Value;
        BusinessBuilder.Must(business.Accept(invitation.Id, _martin, email, Now));
        Told(business);
        return business;
    }
}
