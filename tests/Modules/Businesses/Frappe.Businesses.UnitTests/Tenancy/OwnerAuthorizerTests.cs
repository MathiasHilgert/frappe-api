using Frappe.Businesses.Application.Businesses.CreateBusiness;
using Frappe.Businesses.Application.Businesses.GetBusiness;
using Frappe.Businesses.Application.Closing.CloseBusiness;
using Frappe.Businesses.Application.Closing.ReopenBusiness;
using Frappe.Businesses.Application.Owners.LeaveBusiness;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.UnitTests.Tenancy;

/// <summary>What somebody may do in a business, once it is known what they are in it.</summary>
public sealed class OwnerAuthorizerTests
{
    [Test]
    [Arguments(nameof(BusinessState.Open), true, true)]
    [Arguments(nameof(BusinessState.Closing), true, false)]
    [Arguments(nameof(BusinessState.Suspended), true, false)]
    [Arguments(nameof(BusinessState.Archived), false, false)]
    [Arguments(nameof(BusinessState.Erased), false, false)]
    public async Task Owner_DoesEverythingWhileItIsOpen_AndLooksWhileItCanComeBack(
        string state,
        bool looks,
        bool changes
    )
    {
        OwnerMembership owner = new(OwnerRole.Owner, Enum.Parse<BusinessState>(state));

        await Assert.That(IsAllowed(owner, typeof(GetBusiness))).IsEqualTo(looks);
        await Assert.That(IsAllowed(owner, typeof(CreateBusiness))).IsEqualTo(changes);

        // Nobody is kept in by a business that is closing or suspended, and that is when it is closed or opened again: the
        // business says which of the two it admits.
        await Assert.That(IsAllowed(owner, typeof(LeaveBusiness))).IsEqualTo(looks);
        await Assert.That(IsAllowed(owner, typeof(CloseBusiness))).IsEqualTo(looks);
        await Assert.That(IsAllowed(owner, typeof(ReopenBusiness))).IsEqualTo(looks);
    }

    [Test]
    public async Task WhoeverIsNothingInIt_DoesNothing_ButWhatIsOfEverybody()
    {
        await Assert.That(IsAllowed(membership: null, typeof(GetBusiness))).IsFalse();
        await Assert.That(IsAllowed(new SomebodyElse(), typeof(GetBusiness))).IsFalse();
        await Assert.That(IsAllowed(membership: null, typeof(GetBusiness), new PublicAttribute())).IsTrue();
    }

    private static bool IsAllowed(Membership? membership, Type message, PolicyAttribute? policy = null)
    {
        // It decides with what was already read: there is no database here.
        OwnerAuthorizer authorizer = new(null!);
        TestPrincipal caller = new(
            PrincipalKind.User,
            "somebody",
            TenantId: null,
            new HashSet<string>(StringComparer.Ordinal)
        );
        return authorizer.IsAllowed(
            new(
                new TenantScopedPrincipal(caller, new(Guid.CreateVersion7())) { Membership = membership },
                policy ?? new PermissionAttribute(BusinessPermissions.View),
                message
            )
        );
    }

    private sealed record SomebodyElse : Membership;
}
