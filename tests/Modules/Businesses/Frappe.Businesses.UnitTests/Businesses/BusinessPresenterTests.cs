using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.UnitTests.Fakes;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class BusinessPresenterTests
{
    private const string OfOwner = "businesses.business.view,businesses.owner.leave,menus.menu.edit,menus.menu.view";

    private const string OfOwnerToLook = "businesses.business.view,businesses.owner.leave,menus.menu.view";

    private const string OfPrimary =
        "businesses.business.close,businesses.business.view,businesses.owner.invite,businesses.owner_invitation.view,businesses.ownership_transfer.offer,menus.menu.edit,menus.menu.view";

    private const string OfPrimaryToLook = "businesses.business.view,businesses.owner_invitation.view,menus.menu.view";

    private const string OfPrimaryWhoMayReopen =
        "businesses.business.reopen,businesses.business.view,businesses.owner_invitation.view,menus.menu.view";

    private const string OfPrimaryWhoMayClose =
        "businesses.business.close,businesses.business.view,businesses.owner_invitation.view,menus.menu.view";

    [Test]
    [Arguments(false, false, false, OfOwner)]
    [Arguments(false, true, false, OfOwnerToLook)]
    [Arguments(false, false, true, OfOwnerToLook)]
    [Arguments(true, false, false, OfPrimary)]
    [Arguments(true, true, false, OfPrimaryWhoMayReopen)]
    [Arguments(true, false, true, OfPrimaryWhoMayClose)]
    [Arguments(true, true, true, OfPrimaryToLook)]
    public async Task Owner_IsToldWhatTheyMayDo_InTheStateItIsIn(
        bool isPrimary,
        bool isClosing,
        bool isSuspended,
        string permissions
    )
    {
        FakeSurroundings around = new();
        BusinessLife life = new(
            isClosing ? BusinessBuilder.Now : null,
            isClosing ? BusinessBuilder.Now.AddDays(30) : null,
            isSuspended ? BusinessBuilder.Now : null,
            ArchivedAt: null,
            ErasedAt: null
        );

        var shown = new BusinessPresenter(around, around).Present(
            new(
                life,
                isPrimary ? OwnerRole.PrimaryOwner : OwnerRole.Owner,
                TransferOffer: null,
                IsOfferedToThem: false,
                BusinessBuilder.Profile(BusinessId.New()),
                FakeBusinessTypes.Names
            )
        );

        await Assert.That(string.Join(',', shown.Permissions)).IsEqualTo(permissions);
        await Assert.That(shown.OwnershipTransfer).IsNull();
    }

    /// <summary>Every owner sees that it is offered, and only whoever it is offered to is told that they may answer.</summary>
    [Test]
    [Arguments(true, 1)]
    [Arguments(false, 0)]
    public async Task OfferOfTheBusiness_IsAnsweredByWhoeverItIsFor(bool isTheirs, int mayAnswer)
    {
        FakeSurroundings around = new();
        PersonId person = new(Guid.CreateVersion7());

        var shown = new BusinessPresenter(around, around).Present(
            new(
                new(ClosedAt: null, ClosesOn: null, SuspendedAt: null, ArchivedAt: null, ErasedAt: null),
                OwnerRole.Owner,
                new(OwnershipTransferOfferId.New(), person, BusinessBuilder.Now),
                isTheirs,
                BusinessBuilder.Profile(BusinessId.New()),
                FakeBusinessTypes.Names
            )
        );

        await Assert.That(shown.OwnershipTransfer).IsEqualTo(new(person.Value, BusinessBuilder.Now));
        await Assert
            .That(shown.Permissions.Count(permission => permission is BusinessPermissions.AnswerTransfer))
            .IsEqualTo(mayAnswer);
    }
}
