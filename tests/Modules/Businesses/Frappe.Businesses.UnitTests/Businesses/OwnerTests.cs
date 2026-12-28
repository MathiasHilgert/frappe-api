using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.UnitTests.Businesses;

/// <summary>Who comes into a business, who goes out, and who decides it.</summary>
public sealed class OwnerTests
{
    private const string Gone = OwnerInvitationErrors.NotFoundCode;

    private static readonly DateTimeOffset Now = BusinessBuilder.Now;
    private static readonly InvitedEmail Martin = InvitedEmail.Create("martin@example.com").Value;

    private readonly PersonId _juana = new(Guid.CreateVersion7());
    private readonly PersonId _martin = new(Guid.CreateVersion7());

    [Test]
    public async Task Inviting_WaitsForSevenDays_AndIsTold()
    {
        var business = Open();

        var invited = business.Invite(_juana, Martin, isOwner: false, Now);

        var invitation = business.Invitations.Single();
        await Assert.That(invited.Value).IsEqualTo(invitation);
        await Assert.That(invitation.Email).IsEqualTo(Martin);
        await Assert.That(invitation.InvitedBy).IsEqualTo(_juana);
        await Assert.That(invitation.Number).IsEqualTo(1);
        await Assert.That(invitation.ExpiresAt).IsEqualTo(Now.AddDays(7));
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new OwnerInvited(business.Id, invitation.Id, _juana, Now, Now.AddDays(7))]);
    }

    [Test]
    public async Task OnlyThePrimaryOwner_DecidesWhoIsIn()
    {
        var business = WithMartin();
        var invitation = Invite(business, "ana@example.com");

        await Assert
            .That(
                CodesOf(
                    business.Invite(_martin, Martin, isOwner: false, Now).Error,
                    business.SendAgain(invitation.Id, _martin, Now).Error,
                    business.CancelInvitation(invitation.Id, _martin, Now).Error,
                    business.RemoveOwner(_juana, _martin, Now).Error
                )
            )
            .IsEquivalentTo([OwnerErrors.NotPrimaryCode]);
        await Assert.That(business.Owners).Count().IsEqualTo(2);
        await Assert.That(Told(business)).IsEmpty();
    }

    [Test]
    public async Task Inviting_WhoeverIsAnOwner_OrWasInvited_IsRefused()
    {
        var business = Open();
        Invite(business, Martin.Value);

        await Assert
            .That(business.Invite(_juana, Martin, isOwner: true, Now).Error.Code)
            .IsEqualTo(OwnerErrors.AlreadyOwnerCode);
        await Assert
            .That(business.Invite(_juana, Martin, isOwner: false, Now).Error.Code)
            .IsEqualTo(OwnerInvitationErrors.AlreadyOpenCode);
        await Assert.That(business.Invitations).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Ten_AreAllThereAre_WithTheOnesWhoWereInvited()
    {
        var business = WithMartin();
        for (var place = 3; place <= Business.MostOwners; place++)
            Invite(business, $"owner{place}@example.com");

        await Assert
            .That(business.Invite(_juana, Email("late@example.com"), isOwner: false, Now).Error.Code)
            .IsEqualTo(OwnerErrors.LimitReachedCode);

        // Whoever does not come leaves the place, whether or not the job has passed.
        await Assert
            .That(business.Invite(_juana, Email("late@example.com"), isOwner: false, Now.AddDays(7)).IsSuccess)
            .IsTrue();
        await Assert.That(Told(business).OfType<InvitationExpired>()).Count().IsEqualTo(Business.MostOwners - 2);
    }

    [Test]
    public async Task AnAddressWhoseInvitationExpired_IsInvitedAgain()
    {
        var business = Open();
        var first = Invite(business, Martin.Value);

        var second = business.Invite(_juana, Martin, isOwner: false, Now.AddDays(7)).Value;

        await Assert.That(second.Id).IsNotEqualTo(first.Id);
        await Assert.That(first.EndedAt).IsEqualTo(Now.AddDays(7));
        await Assert.That(business.Accept(first.Id, _martin, Martin, Now.AddDays(7)).Error.Code).IsEqualTo(Gone);
    }

    [Test]
    public async Task SendingAgain_StartsSevenDays_AndTheLinkBeforeIsGoodNoMore()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);
        var later = Now.AddDays(3);

        BusinessBuilder.Must(business.SendAgain(invitation.Id, _juana, later));

        await Assert.That(invitation.ExpiresAt).IsEqualTo(later.AddDays(7));
        await Assert.That(invitation.IsGoodFor(number: 1, later)).IsFalse();
        await Assert.That(invitation.IsGoodFor(number: 2, later)).IsTrue();
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new InvitationSentAgain(business.Id, invitation.Id, 2, later)]);
    }

    [Test]
    public async Task Accepting_MakesThemAnOwner_Once()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);

        BusinessBuilder.Must(business.Accept(invitation.Id, _martin, Martin, Now));

        await Assert.That(business.Owners.Select(owner => owner.PersonId)).IsEquivalentTo([_juana, _martin]);
        await Assert.That(business.PrimaryOwnerId).IsEqualTo(_juana);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new OwnerJoined(business.Id, _martin, invitation.Id, Now)]);
        await Assert.That(business.Accept(invitation.Id, _martin, Martin, Now).Error.Code).IsEqualTo(Gone);
    }

    [Test]
    public async Task AnInvitation_IsOfItsAddress_AndOfNobodyElse()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);
        var other = Email("other@example.com");

        await Assert
            .That(
                CodesOf(
                    business.Accept(invitation.Id, _martin, other, Now).Error,
                    business.Decline(invitation.Id, other, Now).Error
                )
            )
            .IsEquivalentTo([OwnerInvitationErrors.OtherAddressCode]);
        await Assert.That(invitation.WaitsAt(Now)).IsTrue();
    }

    [Test]
    public async Task WhoeverIsAnOwnerAlready_DoesNotComeInTwice()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);

        // The primary owner changed the address of their account to the one they had invited.
        await Assert
            .That(business.Accept(invitation.Id, _juana, Martin, Now).Error.Code)
            .IsEqualTo(OwnerErrors.AlreadyOwnerCode);
        await Assert.That(business.Owners).Count().IsEqualTo(1);
    }

    [Test]
    [Arguments("cancelled")]
    [Arguments("declined")]
    [Arguments("refused")]
    [Arguments("expired")]
    [Arguments("unknown")]
    public async Task AnInvitationThatIsOver_IsNotThere_ForAnybody(string how)
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);
        var (id, when) = (invitation.Id, Now);
        switch (how)
        {
            case "cancelled":
                BusinessBuilder.Must(business.CancelInvitation(id, _juana, Now));
                break;
            case "declined":
                BusinessBuilder.Must(business.Decline(id, Martin, Now));
                break;
            case "refused":
                BusinessBuilder.Must(business.RefuseLink(id, number: 1, Now));
                break;
            case "expired":
                when = Now.AddDays(7);
                break;
            default:
                id = OwnerInvitationId.New();
                break;
        }

        await Assert
            .That(
                CodesOf(
                    business.Accept(id, _martin, Martin, when).Error,
                    business.Decline(id, Martin, when).Error,
                    business.RefuseLink(id, number: 1, when).Error,
                    business.SendAgain(id, _juana, when).Error,
                    business.CancelInvitation(id, _juana, when).Error
                )
            )
            .IsEquivalentTo([Gone]);
    }

    [Test]
    public async Task LinkOfBefore_RefusesNothing()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);
        BusinessBuilder.Must(business.SendAgain(invitation.Id, _juana, Now));

        await Assert.That(business.RefuseLink(invitation.Id, number: 1, Now).Error.Code).IsEqualTo(Gone);
        await Assert.That(invitation.WaitsAt(Now)).IsTrue();
    }

    /// <summary>Nothing is told while they say no: it would be on record in the business under their name.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task WhoeverSaysNo_IsToldOnce_WhenTheBusinessSettles(bool hasAccount)
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);
        BusinessBuilder.Must(
            hasAccount
                ? business.Decline(invitation.Id, Martin, Now)
                : business.RefuseLink(invitation.Id, number: 1, Now)
        );
        await Assert.That(Told(business)).IsEmpty();

        business.Settle(Now.AddMinutes(5));
        business.Settle(Now.AddMinutes(15));

        await Assert.That(invitation.EndedAt).IsEqualTo(Now.AddMinutes(5));
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new InvitationDeclined(business.Id, invitation.Id, Now.AddMinutes(5))]);
    }

    [Test]
    public async Task Settling_EndsWhatExpired_AndForgetsItADayLater()
    {
        var business = Open();
        var invitation = Invite(business, Martin.Value);

        business.Settle(Now.AddDays(7).AddTicks(-1));
        await Assert.That(invitation.EndedAt).IsNull();

        business.Settle(Now.AddDays(7));
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new InvitationExpired(business.Id, invitation.Id, Now.AddDays(7))]);

        business.Settle(Now.AddDays(8).AddTicks(-1));
        await Assert.That(business.Invitations).Count().IsEqualTo(1);

        business.Settle(Now.AddDays(8));
        await Assert.That(business.Invitations).IsEmpty();
    }

    [Test]
    public async Task Removing_TakesAnOwnerOut_ButNeverThePrimaryOne()
    {
        var business = WithMartin();

        await Assert.That(business.RemoveOwner(_juana, _juana, Now).Error.Code).IsEqualTo(OwnerErrors.IsPrimaryCode);
        await Assert
            .That(business.RemoveOwner(new(Guid.CreateVersion7()), _juana, Now).Error.Code)
            .IsEqualTo(OwnerErrors.NotFoundCode);
        BusinessBuilder.Must(business.RemoveOwner(_martin, _juana, Now));

        await Assert.That(business.Owners.Single().PersonId).IsEqualTo(_juana);
        await Assert
            .That(Told(business))
            .IsEquivalentTo([(IDomainEvent)new OwnerRemoved(business.Id, _martin, _juana, Now)]);
    }

    [Test]
    public async Task Leaving_IsForWhoeverIsNotThePrimaryOne()
    {
        var business = WithMartin();

        await Assert.That(business.Leave(_juana, Now).Error.Code).IsEqualTo(OwnerErrors.IsPrimaryCode);
        BusinessBuilder.Must(business.Leave(_martin, Now));

        await Assert.That(business.Leave(_martin, Now).Error.Code).IsEqualTo(OwnerErrors.NotFoundCode);
        await Assert.That(Told(business)).IsEquivalentTo([(IDomainEvent)new OwnerLeft(business.Id, _martin, Now)]);
    }

    [Test]
    [Arguments("Martin@Example.COM ", "martin@example.com")]
    public async Task Address_IsTheSame_HoweverItIsWritten(string written, string kept) =>
        await Assert.That(InvitedEmail.Create(written).Value.Value).IsEqualTo(kept);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("martin")]
    [Arguments("Martin <martin@example.com>")]
    [Arguments("martin@example.com\u202E")]
    public async Task WhatIsNoAddress_IsRefused(string? written) =>
        await Assert.That(InvitedEmail.Create(written).Error.Code).IsEqualTo(InvitedEmail.InvalidCode);

    [Test]
    public async Task Address_IsNeverWrittenInALog() => await Assert.That(Martin.ToString()).IsEqualTo("***");

    private static InvitedEmail Email(string address) => InvitedEmail.Create(address).Value;

    private static IReadOnlyList<string> CodesOf(params Error[] errors) =>
        [.. errors.Select(error => error.Code).Distinct(StringComparer.Ordinal)];

    /// <summary>What it said since it was last asked.</summary>
    private static IReadOnlyList<IDomainEvent> Told(Business business)
    {
        IAggregateRoot root = business;
        IReadOnlyList<IDomainEvent> told = [.. root.DomainEvents];
        root.ClearDomainEvents();
        return told;
    }

    private Business Open()
    {
        var business = Business.Create(BusinessId.New(), _juana, Now);
        Told(business);
        return business;
    }

    private OwnerInvitation Invite(Business business, string address)
    {
        var invitation = business.Invite(_juana, Email(address), isOwner: false, Now).Value;
        Told(business);
        return invitation;
    }

    private Business WithMartin()
    {
        var business = Open();
        BusinessBuilder.Must(business.Accept(Invite(business, Martin.Value).Id, _martin, Martin, Now));
        Told(business);
        return business;
    }
}
