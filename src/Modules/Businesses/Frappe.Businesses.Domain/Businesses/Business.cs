using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// A brand somebody runs, with one branch or many: who owns it and where it is in its life. What it says of itself is its
/// <c>Profile</c>, which has the same id. It exists before anybody can work inside it, so it is of no tenant: it is the
/// tenant.
/// </summary>
[AuditReadBy(BusinessPermissions.View)]
internal sealed class Business : AggregateRoot<BusinessId>
{
    private readonly List<Owner> _owners = [];

    private Business(BusinessId id, PersonId? primaryOwnerId)
        : base(id) => PrimaryOwnerId = primaryOwnerId;

    /// <summary>The one above the other owners. There is always one, until the business is erased.</summary>
    public PersonId? PrimaryOwnerId { get; private set; }

    /// <summary>Everybody who owns it, the primary one included.</summary>
    public IReadOnlyList<Owner> Owners => _owners;

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset? ClosesOn { get; private set; }

    public DateTimeOffset? SuspendedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset? ErasedAt { get; private set; }

    public BusinessLife Life => new(ClosedAt, ClosesOn, SuspendedAt, ArchivedAt, ErasedAt);

    /// <summary>A business is born open, and whoever creates it is its primary owner.</summary>
    /// <param name="id">The id it is born with. Whoever creates it was given one to work in.</param>
    /// <param name="creator">Whoever creates it.</param>
    /// <param name="now">The current time.</param>
    public static Business Create(BusinessId id, PersonId creator, DateTimeOffset now)
    {
        var business = new Business(id, creator);
        business._owners.Add(Owner.Of(creator, now));
        business.Raise(new BusinessCreated(id, creator, now));
        return business;
    }
}
