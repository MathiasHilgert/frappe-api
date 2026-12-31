using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// Who may still answer an invitation, and until when each one is there. It has no list of its own: it changes the
/// invitations of its business, which is whom everybody asks, and who tells the others.
/// </summary>
/// <param name="invitations">The invitations of the business.</param>
/// <param name="state">Where the business is in its life. Nobody comes into one that is not open.</param>
internal sealed class OwnerInvitations(List<OwnerInvitation> invitations, BusinessState state)
{
    /// <summary>Invites an address, once at a time. The ones that are over have ended before.</summary>
    /// <param name="email">The address.</param>
    /// <param name="by">Whoever invites.</param>
    /// <param name="places">How many owners more there may be, before counting whoever was invited.</param>
    /// <param name="now">The current time.</param>
    public Result<OwnerInvitation> Add(InvitedEmail email, PersonId by, int places, DateTimeOffset now)
    {
        var open = invitations.FindAll(one => one.EndedAt is null);
        if (open.Exists(one => one.Email == email))
            return OwnerInvitationErrors.AlreadyOpen;

        if (open.Count >= places)
            return OwnerErrors.LimitReached;

        var invitation = OwnerInvitation.Of(email, by, now);
        invitations.Add(invitation);
        return invitation;
    }

    /// <summary>The one that somebody may still answer.</summary>
    public Result<OwnerInvitation> Find(OwnerInvitationId id, DateTimeOffset now) =>
        state is BusinessState.Open && invitations.Find(one => one.Id == id && one.WaitsAt(now)) is { } invitation
            ? invitation
            : OwnerInvitationErrors.NotFound;

    /// <summary>The one that whoever has an account with that address may answer: it is of the address it was sent to.</summary>
    public Result<OwnerInvitation> FindFor(InvitedEmail email, OwnerInvitationId id, DateTimeOffset now)
    {
        var found = Find(id, now);
        return found.IsFailure || found.Value.Email == email ? found : OwnerInvitationErrors.OtherAddress;
    }

    /// <summary>The one that whoever has the link with that number may answer. Only the last link is good.</summary>
    public Result<OwnerInvitation> FindByLink(OwnerInvitationId id, int number, DateTimeOffset now)
    {
        var found = Find(id, now);
        return found.IsFailure || found.Value.IsGoodFor(number, now) ? found : OwnerInvitationErrors.NotFound;
    }

    /// <summary>Ends the ones of these that did not end yet.</summary>
    /// <returns>The ones that ended now.</returns>
    public IReadOnlyList<OwnerInvitation> End(Func<OwnerInvitation, bool> which, DateTimeOffset now)
    {
        var ended = invitations.FindAll(one => one.EndedAt is null && which(one));
        ended.ForEach(one => one.End(now));
        return ended;
    }

    /// <summary>Ends the ones that nobody may answer any more: somebody said no, or their days passed.</summary>
    /// <inheritdoc cref="End" path="/returns"/>
    public IReadOnlyList<OwnerInvitation> EndWhatIsOver(DateTimeOffset now) => End(one => !one.WaitsAt(now), now);

    /// <summary>Nobody may answer the ones that were sent until then. They end with the others that are over.</summary>
    public void CutShort(DateTimeOffset sentUntil, DateTimeOffset now) =>
        invitations.FindAll(one => one.WaitsAt(now) && one.SentAt <= sentUntil).ForEach(one => one.CutShort(now));

    /// <summary>Forgets the ones that ended long enough ago.</summary>
    public void Forget(DateTimeOffset now) =>
        invitations.RemoveAll(one => one.EndedAt is { } ended && ended + OwnerInvitation.Kept <= now);
}
