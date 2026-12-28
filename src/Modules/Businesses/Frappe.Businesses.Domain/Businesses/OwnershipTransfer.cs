using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// That a business passed from one primary owner to another. It is kept for as long as the business: support needs it to
/// give back one that was handed over from a stolen account, and the audit forgets.
/// </summary>
[NotAudited("Who became the primary owner, and who is again, is in the audit of the business.")]
internal sealed class OwnershipTransfer(
    OwnershipTransferId id,
    BusinessId businessId,
    PersonId fromPersonId,
    PersonId toPersonId,
    DateTimeOffset offeredAt,
    DateTimeOffset transferredAt
)
{
    public OwnershipTransferId Id { get; private set; } = id;

    public BusinessId BusinessId { get; private set; } = businessId;

    public PersonId FromPersonId { get; private set; } = fromPersonId;

    public PersonId ToPersonId { get; private set; } = toPersonId;

    /// <summary>
    /// When whoever had it decided to pass it. A transfer is of a stolen account when it was offered from it, whenever it was
    /// accepted.
    /// </summary>
    public DateTimeOffset OfferedAt { get; private set; } = offeredAt;

    public DateTimeOffset TransferredAt { get; private set; } = transferredAt;

    /// <summary>When support undid it, because it was made from a stolen account. It is undone once.</summary>
    public DateTimeOffset? UndoneAt { get; private set; }

    public void Undo(DateTimeOffset now) => UndoneAt = now;
}
