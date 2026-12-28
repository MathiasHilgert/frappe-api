using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

/// <summary>
/// That a business passed from one primary owner to another. It is kept for as long as the business: support needs it to
/// give back one that was handed over from a stolen account, and the audit forgets.
/// </summary>
[NotAudited("It is written once and never changes. Who became the primary owner is in the audit of the business.")]
internal sealed class OwnershipTransfer(
    OwnershipTransferId id,
    BusinessId businessId,
    PersonId fromPersonId,
    PersonId toPersonId,
    DateTimeOffset transferredAt
)
{
    public OwnershipTransferId Id { get; private set; } = id;

    public BusinessId BusinessId { get; private set; } = businessId;

    public PersonId FromPersonId { get; private set; } = fromPersonId;

    public PersonId ToPersonId { get; private set; } = toPersonId;

    public DateTimeOffset TransferredAt { get; private set; } = transferredAt;
}
