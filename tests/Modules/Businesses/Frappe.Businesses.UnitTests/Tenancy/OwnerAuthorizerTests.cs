using Frappe.Businesses.Application.Businesses.CreateBusiness;
using Frappe.Businesses.Application.Businesses.GetBusiness;
using Frappe.Businesses.Application.Closing.CloseBusiness;
using Frappe.Businesses.Application.Closing.ReopenBusiness;
using Frappe.Businesses.Application.Owners.LeaveBusiness;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Testing;
using Npgsql;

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

        // Nor is anybody left unable to take from the sight of others what may be their home.
        await Assert.That(IsAllowed(owner, typeof(HideSomething))).IsEqualTo(looks);
    }

    [Test]
    public async Task WhoeverIsNothingInIt_DoesNothing_ButWhatIsOfEverybody()
    {
        await Assert.That(IsAllowed(membership: null, typeof(GetBusiness))).IsFalse();
        await Assert.That(IsAllowed(new SomebodyElse(), typeof(GetBusiness))).IsFalse();
        await Assert.That(IsAllowed(membership: null, typeof(GetBusiness), new PublicAttribute())).IsTrue();
    }

    /// <summary>Somebody is woken up by it, so what is counted is the database that does not answer and nothing else.</summary>
    [Test]
    public async Task DatabaseThatDoesNotAnswer_IsCounted_AndNobodyIsLetIn()
    {
        await using var nobody = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Timeout=2;Username=x;Password=x");
        OwnerAuthorizer authorizer = new(nobody);
        using MetricRecorder reads = new("frappe.businesses.ownership.reads");

        await Assert
            .That(async () => await authorizer.FindMembershipAsync(Person(), new(Guid.CreateVersion7()), default))
            .Throws<NpgsqlException>();
        await authorizer.FindMembershipAsync(Person("a machine"), new(Guid.CreateVersion7()), default);

        // Whoever leaves says nothing of the database.
        await Assert
            .That(async () => await authorizer.FindMembershipAsync(Person(), new(Guid.CreateVersion7()), new(true)))
            .Throws<OperationCanceledException>();

        await Assert
            .That(reads.Measurements.Single().Labels["frappe.businesses.ownership.answered"])
            .IsEqualTo(bool.FalseString);
    }

    private static TestPrincipal Person(string? id = null) =>
        new(
            PrincipalKind.User,
            id ?? Guid.CreateVersion7().ToString(),
            TenantId: null,
            new HashSet<string>(StringComparer.Ordinal)
        );

    private static bool IsAllowed(Membership? membership, Type message, PolicyAttribute? policy = null)
    {
        // It decides with what was already read: there is no database here.
        OwnerAuthorizer authorizer = new(null!);
        return authorizer.IsAllowed(
            new(
                new TenantScopedPrincipal(Person("somebody"), new(Guid.CreateVersion7())) { Membership = membership },
                policy ?? new PermissionAttribute(BusinessPermissions.View),
                message
            )
        );
    }

    private sealed record SomebodyElse : Membership;

    [Permission("businesses.something.edit"), EvenWhenStopped]
    private sealed record HideSomething;
}
