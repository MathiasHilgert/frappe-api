using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.UnitTests.Fakes;

namespace Frappe.Businesses.UnitTests.Businesses;

public sealed class BusinessPresenterTests
{
    private const string Everything = "businesses.business.view,menus.menu.edit,menus.menu.view";
    private const string ToLook = "businesses.business.view,menus.menu.view";

    [Test]
    [Arguments(false, false, Everything)]
    [Arguments(true, false, ToLook)]
    [Arguments(false, true, ToLook)]
    public async Task Owner_IsToldWhatTheyMayDo_InTheStateItIsIn(bool isClosing, bool isSuspended, string permissions)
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
            new(life, OwnerRole.Owner, BusinessBuilder.Profile(BusinessId.New()), FakeBusinessTypes.Names)
        );

        await Assert.That(string.Join(',', shown.Permissions)).IsEqualTo(permissions);
    }
}
