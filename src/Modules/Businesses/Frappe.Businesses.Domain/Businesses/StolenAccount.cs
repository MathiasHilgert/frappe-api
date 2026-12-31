namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// That somebody else had the account of a person, and what they decided in one business with it. Only the primary owner
/// decides who comes in, so what tells their decisions from those of others is who that was at each moment, and how they came
/// to be it. The day alone does not: another person may have had the business while the account was stolen, and whoever the
/// thief gave it to goes on having it once the account is back.
/// </summary>
/// <param name="personId">Whose account.</param>
/// <param name="takenAt">Since when somebody else had it.</param>
/// <param name="givenBackAt">Until when.</param>
/// <param name="primary">Who the primary owner is now. One that never passed to anybody was always of them.</param>
/// <param name="transfers">Every time that the business passed from one primary owner to another.</param>
internal sealed class StolenAccount(
    PersonId personId,
    DateTimeOffset takenAt,
    DateTimeOffset givenBackAt,
    PersonId primary,
    IReadOnlyList<OwnershipTransfer> transfers
)
{
    public PersonId PersonId { get; } = personId;

    /// <summary>
    /// The transfer that was offered from the account and that the business is still in other hands for, whoever has it by
    /// now; none when it was never handed over, or came back since.
    /// </summary>
    public OwnershipTransfer? HandedOver => PrimaryAt(DateTimeOffset.MaxValue).BecauseOf;

    /// <summary>
    /// Whether what the business decided then came from the stolen account: from whoever was using it, or from somebody who
    /// was the primary owner because of them.
    /// </summary>
    public bool Decided(DateTimeOffset at)
    {
        var who = PrimaryAt(at);
        return who.PersonId == PersonId ? IsTaken(at) : who.BecauseOf is not null;
    }

    /// <summary>
    /// Whose the business has to be again, and who has to be out of it; none when neither changes. Whoever has it by right
    /// keeps it, also when they came in like that: its owner chose them since, with the account in their hands. What still
    /// waits for an answer is not in it: <see cref="Decided"/> says it of each.
    /// </summary>
    /// <param name="current">Who the primary owner is at this moment, also after an earlier theft was undone.</param>
    /// <param name="owners">Everybody who owns it.</param>
    public TakeoverUndone? WhatToUndo(PersonId current, IReadOnlyList<Owner> owners)
    {
        var isGivenBack = current != PersonId && HandedOver is not null;
        var stays = isGivenBack ? PersonId : current;
        List<PersonId> gone =
        [
            .. owners
                .Where(owner => owner.PersonId != PersonId && owner.PersonId != stays)
                .Where(owner => Decided(owner.LetInAt))
                .Select(owner => owner.PersonId),
        ];
        return isGivenBack || gone.Count > 0 ? new(isGivenBack ? current : null, gone) : null;
    }

    private bool IsTaken(DateTimeOffset at) => at >= takenAt && at <= givenBackAt;

    /// <summary>Goes over what happened until then, in order. A transfer that was undone leaves things as they were before it.</summary>
    private Primary PrimaryAt(DateTimeOffset at)
    {
        Primary current = new(transfers.MinBy(one => one.TransferredAt)?.FromPersonId ?? primary, BecauseOf: null);
        Dictionary<OwnershipTransferId, Primary> before = [];
        var changes = transfers
            .Select(transfer => (At: transfer.TransferredAt, Transfer: transfer, IsUndone: false))
            .Concat(
                transfers
                    .Where(transfer => transfer.UndoneAt is not null)
                    .Select(transfer => (At: transfer.UndoneAt!.Value, Transfer: transfer, IsUndone: true))
            )
            .Where(change => change.At <= at)
            .OrderBy(change => change.At);
        foreach (var (_, transfer, isUndone) in changes)
        {
            if (isUndone)
            {
                current = before[transfer.Id];
                continue;
            }

            before[transfer.Id] = current;
            current = new(transfer.ToPersonId, BecauseOf(transfer, current));
        }

        return current;
    }

    private OwnershipTransfer? BecauseOf(OwnershipTransfer transfer, Primary previous)
    {
        if (transfer.FromPersonId == PersonId)
            return IsTaken(transfer.OfferedAt) ? transfer : null;

        return transfer.ToPersonId == PersonId ? null : previous.BecauseOf;
    }

    /// <summary>Who was the primary owner at some moment.</summary>
    /// <param name="PersonId">Who.</param>
    /// <param name="BecauseOf">The transfer from the stolen account that they were it for, if any.</param>
    private sealed record Primary(PersonId PersonId, OwnershipTransfer? BecauseOf);
}
