using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.UnitTests.Fakes;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class BusinessPresenterTests
{
    private const string OfOwner = "businesses.business.view,businesses.owner.leave,menus.menu.edit,menus.menu.view";

    private const string OfOwnerToLook = "businesses.business.view,businesses.owner.leave,menus.menu.view";

    private const string OfPrimary =
        "businesses.business.view,businesses.owner.invite,businesses.owner_invitation.view,menus.menu.edit,menus.menu.view";

    private const string OfPrimaryToLook = "businesses.business.view,businesses.owner_invitation.view,menus.menu.view";

    [Test]
    [Arguments(false, false, false, OfOwner)]
    [Arguments(false, true, false, OfOwnerToLook)]
    [Arguments(false, false, true, OfOwnerToLook)]
    [Arguments(true, false, false, OfPrimary)]
    [Arguments(true, true, false, OfPrimaryToLook)]
    [Arguments(true, false, true, OfPrimaryToLook)]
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
                BusinessBuilder.Profile(BusinessId.New()),
                FakeBusinessTypes.Names
            )
        );

        await Assert.That(string.Join(',', shown.Permissions)).IsEqualTo(permissions);
    }
}
