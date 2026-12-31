using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>How a business is closed, opened again and archived.</summary>
public sealed class ClosingTests
{
    private static readonly DateTimeOffset Now = BusinessBuilder.Now;
    private static readonly DateTimeOffset End = Now.AddDays(30);

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());

    [Test]
    public async Task Closing_GivesThirtyDays_AndCancelsWhatWaited()
    {
        var business = WithTwo();
        var invitation = business.Invite(_juana, Email("late@example.com"), isOwner: false, Now).Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);

        var closed = business.Close(_juana, Now);

        await Assert.That(closed.Value).IsEqualTo(End);
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Closing);
        await Assert.That(business.TransferOffer).IsNull();
        await Assert.That(invitation.WaitsAt(Now)).IsFalse();
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)new OwnershipTransferWithdrawn(business.Id, _martin, Now),
                new InvitationCancelled(business.Id, invitation.Id, Now),
                new BusinessClosed(business.Id, _juana, Now, End),
            ]);
    }

    [Test]
    public async Task OnlyThePrimaryOwner_ClosesIt_AndOpensItAgain()
    {
        var business = WithTwo();

        await Assert.That(business.Close(_martin, Now).Error.Code).IsEqualTo(OwnerErrors.NotPrimaryCode);
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Open);

        BusinessBuilder.Must(business.Close(_juana, Now));

        await Assert.That(business.Reopen(_martin, Now).Error.Code).IsEqualTo(OwnerErrors.NotPrimaryCode);
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Closing);
    }

    [Test]
    public async Task ClosedTwice_ItsDaysStayTheSame()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));
        Told(business);

        var again = business.Close(_juana, Now.AddDays(5));

        await Assert.That(again.Error.Code).IsEqualTo(BusinessErrors.AlreadyClosedCode);
        await Assert.That(business.ClosesOn).IsEqualTo(End);
        await Assert.That(Told(business)).IsEmpty();
    }

    [Test]
    public async Task ClosedWhileItIsSuspended_IsNotClosedTwice()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Suspend(SuspensionReason.Misuse, Now));
        BusinessBuilder.Must(business.Close(_juana, Now));

        var again = business.Close(_juana, Now.AddDays(1));

        await Assert.That(again.Error.Code).IsEqualTo(BusinessErrors.AlreadyClosedCode);
        await Assert.That(business.ClosesOn).IsEqualTo(End);
    }

    [Test]
    public async Task OpenedAgain_ItIsAsItWas_AndMayBeClosedAnew()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));
        business.RemindOfClosing(End.AddDays(-7));
        Told(business);
        var later = End.AddDays(-1);

        var reopened = business.Reopen(_juana, later);

        await Assert.That(reopened.IsSuccess).IsTrue();
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Open);
        await Assert
            .That((business.ClosedAt, business.ClosesOn, business.ClosingRemindedAt))
            .IsEqualTo((null, null, null));
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin]);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new BusinessReopened(business.Id, _juana, later)]);
        await Assert.That(business.Reopen(_juana, later).Error.Code).IsEqualTo(BusinessErrors.NotClosedCode);

        // Its days are new, and so is the reminder.
        await Assert.That(business.Close(_juana, later).Value).IsEqualTo(later.AddDays(30));
        await Assert.That(business.RemindOfClosing(later.AddDays(23))).IsTrue();
    }

    /// <summary>The clock says when it is over: until then nothing was lost.</summary>
    [Test]
    public async Task OpenedAgain_AfterItsLastDay_WhenTheClockDidNotPass()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));

        await Assert.That(business.Reopen(_juana, End.AddMinutes(5)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task OwnersAreReminded_OnceInTheLastWeek()
    {
        var business = WithTwo();
        await Assert.That(business.RemindOfClosing(Now)).IsFalse();
        BusinessBuilder.Must(business.Close(_juana, Now));
        Told(business);
        var lastWeek = End.AddDays(-7);

        await Assert.That(business.RemindOfClosing(lastWeek.AddTicks(-1))).IsFalse();
        await Assert.That(business.RemindOfClosing(lastWeek)).IsTrue();
        await Assert.That(business.RemindOfClosing(lastWeek.AddDays(1))).IsFalse();

        await Assert.That(Told(business)).IsEquivalentTo([(IDomainEvent)new ClosingSoon(business.Id, End, lastWeek)]);
    }

    [Test]
    public async Task ReminderThatComesTooLate_IsNotSaid()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));

        await Assert.That(business.RemindOfClosing(End)).IsFalse();
    }

    [Test]
    public async Task WhenItsDaysEnd_ItIsArchived_Once_AndNobodyOpensIt()
    {
        var business = WithTwo();
        BusinessBuilder.Must(business.Close(_juana, Now));
        Told(business);

        business.Settle(End.AddTicks(-1));
        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Closing);

        business.Settle(End);
        business.Settle(End.AddDays(1));

        await Assert.That(business.Life.State).IsEqualTo(BusinessState.Archived);
        await Assert.That(Told(business)).IsEquivalentTo([(IDomainEvent)new BusinessArchived(business.Id, End)]);
        await Assert.That(business.Reopen(_juana, End).Error.Code).IsEqualTo(BusinessErrors.NotClosedCode);
        await Assert.That(business.Close(_juana, End).Error.Code).IsEqualTo(BusinessErrors.AlreadyClosedCode);
    }

    private static InvitedEmail Email(string address) => InvitedEmail.Create(address).Value;

    /// <summary>What it said since it was last asked.</summary>
    private static IReadOnlyList<IDomainEvent> Told(Business business)
    {
        IAggregateRoot root = business;
        IReadOnlyList<IDomainEvent> told = [.. root.DomainEvents];
        root.ClearDomainEvents();
        return told;
    }

    /// <summary>Of Juana, with Martín.</summary>
    private Business WithTwo()
    {
        var business = Business.Create(BusinessId.New(), _juana, Now);
        var address = Email("martin@example.com");
        var invitation = business.Invite(_juana, address, isOwner: false, Now).Value;
        BusinessBuilder.Must(business.Accept(invitation.Id, _martin, address, Now));
        Told(business);
        return business;
    }
}
