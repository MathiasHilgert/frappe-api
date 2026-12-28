using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>How a business passes from one primary owner to another.</summary>
public sealed class OwnershipTransferTests
{
    private const string Gone = OwnershipTransferErrors.NotFoundCode;

    private static readonly DateTimeOffset Now = BusinessBuilder.Now;

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());
    private readonly PersonId _ana = new(Guid.CreateVersion7());

    [Test]
    public async Task Offering_ChangesNothingYet_AndWaitsSevenDays()
    {
        var business = WithThree();

        var offered = business.OfferTransfer(_martin, _juana, Now);

        await Assert.That(offered.Value).IsEqualTo(business.TransferOffer);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)
                    new OwnershipTransferOffered(business.Id, offered.Value.Id, _juana, _martin, Now, Now.AddDays(7)),
            ]);
    }

    [Test]
    public async Task BusinessIsOffered_ByThePrimaryOwner_ToAnotherOwner_OnceAtATime()
    {
        var business = WithThree();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);

        await Assert
            .That(
                (string[])
                    [
                        business.OfferTransfer(_ana, _martin, Now).Error.Code,
                        business.OfferTransfer(_juana, _juana, Now).Error.Code,
                        business.OfferTransfer(new(Guid.CreateVersion7()), _juana, Now).Error.Code,
                        business.OfferTransfer(_ana, _juana, Now).Error.Code,
                    ]
            )
            .IsEquivalentTo([
                OwnerErrors.NotPrimaryCode,
                OwnershipTransferErrors.AlreadyPrimaryCode,
                OwnerErrors.NotFoundCode,
                OwnershipTransferErrors.AlreadyOpenCode,
            ]);
        await Assert.That(business.TransferOffer!.PersonId).IsEqualTo(_martin);
        await Assert.That(Told(business)).IsEmpty();
    }

    [Test]
    public async Task Accepting_ChangesWhoIsAbove_KeepsBoth_AndCancelsWhatWasOpen()
    {
        var business = WithThree();
        var invitation = business.Invite(_juana, Email("late@example.com"), isOwner: false, Now).Value;
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);
        var later = Now.AddDays(1);

        var accepted = business.AcceptTransfer(_martin, later);

        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_martin);
        await Assert.That(business.TransferOffer).IsNull();
        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin, _ana]);
        await Assert.That(invitation.WaitsAt(later)).IsFalse();
        await Assert
            .That(Told(business))
            .IsEquivalentTo([
                (IDomainEvent)new InvitationCancelled(business.Id, invitation.Id, later),
                new OwnershipTransferred(business.Id, _juana, _martin, later),
            ]);
        var kept = accepted.Value;
        await Assert
            .That((kept.BusinessId, kept.FromPersonId, kept.ToPersonId, kept.OfferedAt, kept.TransferredAt))
            .IsEqualTo((business.Id, _juana, _martin, Now, later));

        // From here on it is of the other one.
        await Assert.That(business.Leave(_martin, later).Error.Code).IsEqualTo(OwnerErrors.IsPrimaryCode);
        await Assert.That(business.Leave(_juana, later).IsSuccess).IsTrue();
        await Assert.That(business.AcceptTransfer(_martin, later).Error.Code).IsEqualTo(Gone);
    }

    [Test]
    public async Task OnlyWhoeverItIsOfferedTo_Answers()
    {
        var business = WithThree();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));

        await Assert
            .That(
                (string[])
                    [
                        business.AcceptTransfer(_ana, Now).Error.Code,
                        business.AcceptTransfer(_juana, Now).Error.Code,
                        business.DeclineTransfer(_ana, Now).Error.Code,
                    ]
            )
            .ContainsOnly(code => code is OwnershipTransferErrors.OtherPersonCode);
        await Assert.That(business.WithdrawTransfer(_martin, Now).Error.Code).IsEqualTo(OwnerErrors.NotPrimaryCode);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
        await Assert.That(business.TransferOffer).IsNotNull();
    }

    [Test]
    [Arguments("withdrawn")]
    [Arguments("declined")]
    [Arguments("left")]
    [Arguments("removed")]
    [Arguments("expired")]
    [Arguments("never")]
    public async Task OfferThatIsOver_IsNotThere_ForAnybody(string how)
    {
        var business = WithThree();
        if (how is not "never")
            BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));

        Told(business);
        var when = how is "expired" ? Now.AddDays(7) : Now;
        IDomainEvent? told = null;
        switch (how)
        {
            case "withdrawn":
                BusinessBuilder.Must(business.WithdrawTransfer(_juana, Now));
                told = new OwnershipTransferWithdrawn(business.Id, _martin, Now);
                break;
            case "declined":
                BusinessBuilder.Must(business.DeclineTransfer(_martin, Now));
                told = new OwnershipTransferDeclined(business.Id, _juana, _martin, Now);
                break;
            case "left":
                BusinessBuilder.Must(business.Leave(_martin, Now));
                told = new OwnershipTransferWithdrawn(business.Id, _martin, Now);
                break;
            case "removed":
                BusinessBuilder.Must(business.RemoveOwner(_martin, _juana, Now));
                told = new OwnershipTransferWithdrawn(business.Id, _martin, Now);
                break;
            default:
                break;
        }

        if (told is not null)
            await Assert.That(Told(business)).Contains(told);

        await Assert
            .That(
                (string[])
                    [
                        business.AcceptTransfer(_martin, when).Error.Code,
                        business.DeclineTransfer(_martin, when).Error.Code,
                        business.WithdrawTransfer(_juana, when).Error.Code,
                    ]
            )
            .ContainsOnly(code => code is Gone);
        await Assert.That(business.OfferTransfer(_ana, _juana, when).IsSuccess).IsTrue();
    }

    [Test]
    public async Task OfferOfWhoeverStays_IsStillThere_WhenAnotherOwnerGoes()
    {
        var business = WithThree();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));

        BusinessBuilder.Must(business.Leave(_ana, Now));

        await Assert.That(business.TransferOffer!.PersonId).IsEqualTo(_martin);
    }

    [Test]
    public async Task Settling_EndsTheOfferThatExpired_Once()
    {
        var business = WithThree();
        BusinessBuilder.Must(business.OfferTransfer(_martin, _juana, Now));
        Told(business);

        business.Settle(Now.AddDays(7).AddTicks(-1));
        await Assert.That(business.TransferOffer).IsNotNull();

        business.Settle(Now.AddDays(7));
        business.Settle(Now.AddDays(7));

        await Assert.That(business.TransferOffer).IsNull();
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new OwnershipTransferExpired(business.Id, _martin, Now.AddDays(7))]);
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

    /// <summary>Of Juana, with Martín and Ana.</summary>
    private Business WithThree()
    {
        var business = Business.Create(BusinessId.New(), _juana, Now);
        foreach (var (person, name) in new[] { (_martin, "martin"), (_ana, "ana") })
        {
            var address = Email($"{name}@example.com");
            var invitation = business.Invite(_juana, address, isOwner: false, Now).Value;
            BusinessBuilder.Must(business.Accept(invitation.Id, person, address, Now));
        }

        Told(business);
        return business;
    }
}
