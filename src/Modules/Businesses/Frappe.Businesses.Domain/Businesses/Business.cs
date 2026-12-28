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

    /// <summary>The owner it is offered to, if any. There is one offer at a time.</summary>
    public OwnershipTransferOffer? TransferOffer =>
        OwnershipTransferOffer.Of(TransferOfferId, TransferOfferedTo, TransferOfferExpiresAt);

    [NotAudited("It tells an offer from the next one. Whom it was made to, and until when, is audited.")]
    public OwnershipTransferOfferId? TransferOfferId { get; private set; }

    /// <summary>Whom it is offered to. <see cref="TransferOffer"/> as its row keeps it, with what comes next.</summary>
    public PersonId? TransferOfferedTo { get; private set; }

    public DateTimeOffset? TransferOfferExpiresAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset? ClosesOn { get; private set; }

    /// <summary>When its owners were told that the days to open it again are ending. Each closure has its own.</summary>
    public DateTimeOffset? ClosingRemindedAt { get; private set; }

    public DateTimeOffset? SuspendedAt { get; private set; }

    /// <summary>Why it is suspended, while it is.</summary>
    public SuspensionReason? SuspensionReason { get; private set; }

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

        _owners.Add(Owner.Of(person, now, answered.Value.SentAt));
        answered.Value.End(now);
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

        var gone = TakeOut(person, now);
        if (gone.IsSuccess)
            Raise(new OwnerRemoved(Id, person, by, now));

        return gone;
    }

    /// <summary>An owner goes on their own. It is the one thing they may do in a business that is not open.</summary>
    public Result Leave(PersonId person, DateTimeOffset now)
    {
        var gone = TakeOut(person, now);
        if (gone.IsSuccess)
            Raise(new OwnerLeft(Id, person, now));

        return gone;
    }

    /// <summary>Offers the business to another of its owners. It changes nothing until they accept.</summary>
    /// <param name="person">Whom it is offered to.</param>
    /// <param name="by">Whoever offers it.</param>
    /// <param name="now">The current time.</param>
    public Result<OwnershipTransferOffer> OfferTransfer(PersonId person, PersonId by, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        EndWhatIsOver(now);
        if (person == PrimaryOwnerId)
            return OwnershipTransferErrors.AlreadyPrimary;

        if (!_owners.Exists(owner => owner.PersonId == person))
            return OwnerErrors.NotFound;

        if (TransferOffer is not null)
            return OwnershipTransferErrors.AlreadyOpen;

        OwnershipTransferOffer offer = new(OwnershipTransferOfferId.New(), person, now + OwnershipTransferOffer.Lasts);
        Keep(offer);
        Raise(new OwnershipTransferOffered(Id, offer.Id, by, person, now, offer.ExpiresAt));
        return offer;
    }

    /// <summary>The primary owner takes the offer back.</summary>
    public Result WithdrawTransfer(PersonId by, DateTimeOffset now)
    {
        if (RefusalOf(by) is { } refused)
            return refused;

        if (TransferOffer is not { } offer || !offer.WaitsAt(now))
            return OwnershipTransferErrors.NotFound;

        Withdraw(offer.PersonId, now);
        return Result.Success;
    }

    /// <summary>
    /// Whoever it was offered to is the primary owner from now on, and whoever was stays as an owner. The invitations that
    /// wait are cancelled: from here on another person decides who comes in.
    /// </summary>
    public Result<OwnershipTransfer> AcceptTransfer(PersonId person, DateTimeOffset now)
    {
        if (RefusalOfAnswer(person, now) is { } refused)
            return refused;

        var (previous, offeredAt) = (PrimaryOwnerId!.Value, TransferOffer!.OfferedAt);
        PrimaryOwnerId = person;
        Keep(offer: null);
        CancelWhatWaits(now);
        Raise(new OwnershipTransferred(Id, previous, person, now));
        return new OwnershipTransfer(OwnershipTransferId.New(), Id, previous, person, offeredAt, now);
    }

    public Result DeclineTransfer(PersonId person, DateTimeOffset now)
    {
        if (RefusalOfAnswer(person, now) is { } refused)
            return refused;

        Keep(offer: null);
        Raise(new OwnershipTransferDeclined(Id, PrimaryOwnerId!.Value, person, now));
        return Result.Success;
    }

    /// <summary>
    /// Closes the business. From now on its owners only look, and for thirty days it may be opened again. One that is
    /// suspended may be closed too: its days run all the same.
    /// </summary>
    public Result<DateTimeOffset> Close(PersonId by, DateTimeOffset now)
    {
        if (PrimaryOwnerId != by)
            return OwnerErrors.NotPrimary;

        if (Life.State is not (BusinessState.Open or BusinessState.Suspended) || ClosedAt is not null)
            return BusinessErrors.AlreadyClosed;

        var closesOn = now + BusinessLife.OpensAgainFor;
        (ClosedAt, ClosesOn, ClosingRemindedAt) = (now, closesOn, null);
        CancelWhatWaits(now);
        Raise(new BusinessClosed(Id, by, now, closesOn));
        return closesOn;
    }

    /// <summary>Opens it again, as it was. What waited for an answer was cancelled and does not come back.</summary>
    public Result Reopen(PersonId by, DateTimeOffset now)
    {
        if (PrimaryOwnerId != by)
            return OwnerErrors.NotPrimary;

        if (!Life.IsClosing)
            return BusinessErrors.NotClosed;

        if (SuspendedAt is not null)
            return BusinessErrors.Suspended;

        (ClosedAt, ClosesOn, ClosingRemindedAt) = (null, null, null);
        Raise(new BusinessReopened(Id, by, now));
        return Result.Success;
    }

    /// <summary>
    /// Whoever runs the platform stops it: its owners only look, and what waited for an answer is cancelled. One that is
    /// closing may be suspended too, and its days run all the same.
    /// </summary>
    public Result Suspend(SuspensionReason reason, DateTimeOffset now)
    {
        if (ErasedAt is not null)
            return BusinessErrors.Erased;

        if (ArchivedAt is not null)
            return BusinessErrors.Archived;

        if (SuspendedAt is not null)
            return BusinessErrors.AlreadySuspended;

        CancelWhatWaits(now);
        (SuspendedAt, SuspensionReason) = (now, reason);
        Raise(new BusinessSuspended(Id, reason, now));
        return Result.Success;
    }

    /// <summary>Lifts the suspension. One that is closed goes on being so.</summary>
    public Result Reinstate(DateTimeOffset now)
    {
        if (SuspendedAt is null)
            return BusinessErrors.NotSuspended;

        (SuspendedAt, SuspensionReason) = (null, null);
        Raise(new BusinessReinstated(Id, now));
        return Result.Success;
    }

    /// <summary>Brings back one whose days to be opened again ended. One that is suspended needs that lifted first.</summary>
    public Result Recover(DateTimeOffset now)
    {
        if (ErasedAt is not null)
            return BusinessErrors.Erased;

        if (ArchivedAt is null)
            return BusinessErrors.NotArchived;

        if (SuspendedAt is not null)
            return BusinessErrors.Suspended;

        (ClosedAt, ClosesOn, ClosingRemindedAt, ArchivedAt) = (null, null, null, null);
        Raise(new BusinessReopened(Id, ReopenedBy: null, now));
        return Result.Success;
    }

    /// <summary>
    /// Somebody asked for what is kept of it to be deleted. It only happens to one that was closed: an open one is closed
    /// first by whoever owns it. Nobody owns it from here on, and it never comes back.
    /// </summary>
    public Result Erase(DateTimeOffset now)
    {
        if (ErasedAt is not null)
            return BusinessErrors.Erased;

        if (ClosedAt is null)
            return BusinessErrors.NotClosed;

        _owners.Clear();
        _invitations.Clear();
        Keep(offer: null);
        (PrimaryOwnerId, SuspendedAt, SuspensionReason) = (null, null, null);
        ErasedAt = now;
        Raise(new BusinessErased(Id, now));
        return Result.Success;
    }

    /// <summary>
    /// Undoes what somebody did here with the account of its primary owner. It is theirs again if it was handed over, and
    /// whoever was let in from that account, or by somebody who had the business because of it, is out. Whoever has it for any
    /// other reason keeps it, also when they came in like that: its owner chose them since, with the account in their hands.
    /// </summary>
    public Result<TakeoverUndone> UndoTakeover(StolenAccount stolen, DateTimeOffset now)
    {
        if (PrimaryOwnerId is not { } primary)
            return BusinessErrors.Erased;

        var isGivenBack = primary != stolen.PersonId && stolen.HandedOver is not null;
        var stays = isGivenBack ? stolen.PersonId : primary;
        var gone = _owners
            .Where(owner => owner.PersonId != stolen.PersonId && owner.PersonId != stays)
            .Where(owner => stolen.Decided(owner.LetInAt))
            .Select(owner => owner.PersonId)
            .ToList();
        if (!isGivenBack && gone.Count == 0)
            return BusinessErrors.NothingToUndo;

        EndWhatIsOver(now);
        if (TransferOffer is { } offer && (stolen.Decided(offer.OfferedAt) || gone.Contains(offer.PersonId)))
            Withdraw(offer.PersonId, now);

        CancelInvitations(invitation => stolen.Decided(invitation.SentAt), now);
        if (isGivenBack)
        {
            if (!_owners.Exists(owner => owner.PersonId == stolen.PersonId))
            {
                _owners.Add(Owner.Of(stolen.PersonId, now));
                Raise(new OwnerRestored(Id, stolen.PersonId, now));
            }

            PrimaryOwnerId = stolen.PersonId;
            Raise(new OwnershipGivenBack(Id, primary, stolen.PersonId, now));
        }

        _owners.RemoveAll(owner => gone.Contains(owner.PersonId));
        gone.ForEach(person => Raise(new OwnerExpelled(Id, person, now)));
        return new TakeoverUndone(isGivenBack ? primary : null, gone);
    }

    /// <summary>
    /// Nobody may answer what waits any more. It is said when the business settles, as with anything else that is over:
    /// whoever knows that it has to end is not inside of the business.
    /// </summary>
    public void CutShort(DateTimeOffset sentUntil, DateTimeOffset now)
    {
        if (TransferOffer is { } offer && offer.WaitsAt(now) && offer.OfferedAt <= sentUntil)
            TransferOfferExpiresAt = now;

        foreach (var invitation in _invitations.Where(one => one.WaitsAt(now) && one.SentAt <= sentUntil))
            invitation.CutShort(now);
    }

    /// <summary>
    /// Says, once for each closure, that the days to open it again are ending. It says nothing when there are none left.
    /// </summary>
    /// <returns>Whether its owners have to be told.</returns>
    public bool RemindOfClosing(DateTimeOffset now)
    {
        if (ClosingRemindedAt is not null || !Life.IsInLastWeek(now))
            return false;

        ClosingRemindedAt = now;
        Raise(new ClosingSoon(Id, ClosesOn!.Value, now));
        return true;
    }

    /// <summary>
    /// Ends what is over, and forgets what ended a day ago. Once more changes nothing. A closure is over when the clock says
    /// so and not before: until then nothing was lost, and it may still be opened again.
    /// </summary>
    public void Settle(DateTimeOffset now)
    {
        if (Life.IsClosing && ClosesOn <= now)
        {
            ArchivedAt = now;
            Raise(new BusinessArchived(Id, now));
        }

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

    private Error? RefusalOfAnswer(PersonId person, DateTimeOffset now)
    {
        if (Life.State is not BusinessState.Open || TransferOffer is not { } offer || !offer.WaitsAt(now))
            return OwnershipTransferErrors.NotFound;

        return offer.PersonId == person ? null : OwnershipTransferErrors.OtherPerson;
    }

    private OwnerInvitation? Waiting(OwnerInvitationId id, DateTimeOffset now) =>
        Life.State is BusinessState.Open ? _invitations.Find(one => one.Id == id && one.WaitsAt(now)) : null;

    private Result<OwnerInvitation> Answer(OwnerInvitationId id, InvitedEmail email, DateTimeOffset now)
    {
        if (Waiting(id, now) is not { } invitation)
            return OwnerInvitationErrors.NotFound;

        return invitation.Email == email ? invitation : OwnerInvitationErrors.OtherAddress;
    }

    private Result TakeOut(PersonId person, DateTimeOffset now)
    {
        if (person == PrimaryOwnerId)
            return OwnerErrors.IsPrimary;

        if (_owners.RemoveAll(owner => owner.PersonId == person) == 0)
            return OwnerErrors.NotFound;

        // A business is offered to one of its owners.
        if (TransferOfferedTo == person)
            Withdraw(person, now);

        return Result.Success;
    }

    private void Withdraw(PersonId offeredTo, DateTimeOffset now)
    {
        Keep(offer: null);
        Raise(new OwnershipTransferWithdrawn(Id, offeredTo, now));
    }

    private void Keep(OwnershipTransferOffer? offer) =>
        (TransferOfferId, TransferOfferedTo, TransferOfferExpiresAt) = (offer?.Id, offer?.PersonId, offer?.ExpiresAt);

    /// <summary>The offer of the business and the invitations. Nobody has to answer them any more.</summary>
    private void CancelWhatWaits(DateTimeOffset now)
    {
        EndWhatIsOver(now);
        if (TransferOffer is { } offer)
            Withdraw(offer.PersonId, now);

        CancelInvitations(_ => true, now);
    }

    private void CancelInvitations(Func<OwnerInvitation, bool> which, DateTimeOffset now)
    {
        foreach (var invitation in _invitations.Where(one => one.EndedAt is null && which(one)))
        {
            invitation.End(now);
            Raise(new InvitationCancelled(Id, invitation.Id, now));
        }
    }

    private void EndWhatIsOver(DateTimeOffset now)
    {
        if (TransferOffer is { } offer && !offer.WaitsAt(now))
        {
            Keep(offer: null);
            Raise(new OwnershipTransferExpired(Id, offer.PersonId, now));
        }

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
