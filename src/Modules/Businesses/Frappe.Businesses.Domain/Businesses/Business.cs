using Frappe.Businesses.Domain.Businesses.Events;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// A brand somebody runs, with one branch or many: who owns it and where it is in its life. What it says of itself is its
/// <c>Profile</c>, which has the same id. It exists before anybody can work inside it, so it is of no tenant: it is the
/// tenant.
/// </summary>
[AuditReadBy(BusinessPermissions.View)]
internal sealed class Business : AggregateRoot<BusinessId>
{
    /// <summary>The owners there may be, with the ones who were invited.</summary>
    public const int MostOwners = 10;

    private readonly List<Owner> _owners = [];
    private readonly List<OwnerInvitation> _invitations = [];

    private Business(BusinessId id, PersonId? primaryOwnerId)
        : base(id) => PrimaryOwnerId = primaryOwnerId;

    /// <summary>The one above the other owners. There is always one, until the business is erased.</summary>
    public PersonId? PrimaryOwnerId { get; private set; }

    /// <summary>Everybody who owns it, the primary one included.</summary>
    public IReadOnlyList<Owner> Owners => _owners;

    /// <summary>The ones that wait for an answer, and for a day the ones that are over.</summary>
    public IReadOnlyList<OwnerInvitation> Invitations => _invitations;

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

    /// <summary>Invites whoever reads an address to be an owner.</summary>
    /// <param name="by">Whoever invites.</param>
    /// <param name="email">The address.</param>
    /// <param name="isOwner">Whether it is the one of an owner. Who has which address is of another module.</param>
    /// <param name="now">The current time.</param>
    public Result<OwnerInvitation> Invite(PersonId by, InvitedEmail email, bool isOwner, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        // One that is over holds no place and no address, whether or not the job has passed.
        EndWhatIsOver(now);
        if (isOwner)
            return OwnerErrors.AlreadyOwner;

        var waiting = _invitations.Where(one => one.EndedAt is null).ToList();
        if (waiting.Exists(one => one.Email == email))
            return OwnerInvitationErrors.AlreadyOpen;

        if (_owners.Count + waiting.Count >= MostOwners)
            return OwnerErrors.LimitReached;

        var invitation = OwnerInvitation.Of(email, by, now);
        _invitations.Add(invitation);
        Raise(new OwnerInvited(Id, invitation.Id, by, now, invitation.ExpiresAt));
        return invitation;
    }

    /// <summary>Sends an invitation with another link. The one before is good no more.</summary>
    public Result<OwnerInvitation> SendAgain(OwnerInvitationId id, PersonId by, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        if (Waiting(id, now) is not { } invitation)
            return OwnerInvitationErrors.NotFound;

        invitation.SendAgain(now);
        Raise(new InvitationSentAgain(Id, id, invitation.Number, now));
        return invitation;
    }

    public Result CancelInvitation(OwnerInvitationId id, PersonId by, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        if (Waiting(id, now) is not { } invitation)
            return OwnerInvitationErrors.NotFound;

        invitation.End(now);
        Raise(new InvitationCancelled(Id, id, now));
        return Result.Success;
    }

    /// <summary>Whoever was invited comes in.</summary>
    /// <param name="id">The invitation.</param>
    /// <param name="person">Who answers it.</param>
    /// <param name="email">The address of their account: an invitation is of the address it was sent to.</param>
    /// <param name="now">The current time.</param>
    public Result Accept(OwnerInvitationId id, PersonId person, InvitedEmail email, DateTimeOffset now)
    {
        var answered = Answer(id, email, now);
        if (answered.IsFailure)
            return answered.Error;

        if (_owners.Exists(owner => owner.PersonId == person))
            return OwnerErrors.AlreadyOwner;

        answered.Value.End(now);
        _owners.Add(Owner.Of(person, now));
        Raise(new OwnerJoined(Id, person, id, now));
        return Result.Success;
    }

    /// <summary>
    /// Whoever was invited says no from their account. It is written down and nothing else: the business ends it, and says
    /// so, when it settles. They are not in the business, so what it keeps on record never names their account.
    /// </summary>
    public Result Decline(OwnerInvitationId id, InvitedEmail email, DateTimeOffset now)
    {
        var answered = Answer(id, email, now);
        if (answered.IsFailure)
            return answered.Error;

        answered.Value.Refuse(now);
        return Result.Success;
    }

    /// <summary>Whoever has the link says no without an account.</summary>
    public Result RefuseLink(OwnerInvitationId id, int number, DateTimeOffset now)
    {
        if (Waiting(id, now) is not { } invitation || !invitation.IsGoodFor(number, now))
            return OwnerInvitationErrors.NotFound;

        invitation.Refuse(now);
        return Result.Success;
    }

    /// <summary>Takes an owner out. They are out with their next request.</summary>
    public Result RemoveOwner(PersonId person, PersonId by, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        var gone = TakeOut(person);
        if (gone.IsSuccess)
            Raise(new OwnerRemoved(Id, person, by, now));

        return gone;
    }

    /// <summary>An owner goes on their own. It is the one thing they may do in a business that is not open.</summary>
    public Result Leave(PersonId person, DateTimeOffset now)
    {
        var gone = TakeOut(person);
        if (gone.IsSuccess)
            Raise(new OwnerLeft(Id, person, now));

        return gone;
    }

    /// <summary>Ends what is over, and forgets what ended a day ago. Once more changes nothing.</summary>
    public void Settle(DateTimeOffset now)
    {
        EndWhatIsOver(now);
        _invitations.RemoveAll(one => one.EndedAt is { } ended && ended + OwnerInvitation.Kept <= now);
    }

    /// <summary>
    /// What only the primary owner of an open business does. The platform asked before, and both may have changed since:
    /// this is asked with the business held.
    /// </summary>
    private Error? RefusalOf(PersonId by)
    {
        if (PrimaryOwnerId != by)
            return OwnerErrors.NotPrimary;

        return Life.State is BusinessState.Open ? null : BusinessErrors.NotOpen;
    }

    private OwnerInvitation? Waiting(OwnerInvitationId id, DateTimeOffset now) =>
        Life.State is BusinessState.Open ? _invitations.Find(one => one.Id == id && one.WaitsAt(now)) : null;

    private Result<OwnerInvitation> Answer(OwnerInvitationId id, InvitedEmail email, DateTimeOffset now)
    {
        if (Waiting(id, now) is not { } invitation)
            return OwnerInvitationErrors.NotFound;

        return invitation.Email == email ? invitation : OwnerInvitationErrors.OtherAddress;
    }

    private Result TakeOut(PersonId person)
    {
        if (person == PrimaryOwnerId)
            return OwnerErrors.IsPrimary;

        return _owners.RemoveAll(owner => owner.PersonId == person) > 0 ? Result.Success : OwnerErrors.NotFound;
    }

    private void EndWhatIsOver(DateTimeOffset now)
    {
        foreach (var invitation in _invitations.Where(one => one.EndedAt is null && !one.WaitsAt(now)))
        {
            var isRefused = invitation.RefusedAt is not null;
            invitation.End(now);
            Raise(
                isRefused
                    ? new InvitationDeclined(Id, invitation.Id, now)
                    : new InvitationExpired(Id, invitation.Id, now)
            );
        }
    }
}
