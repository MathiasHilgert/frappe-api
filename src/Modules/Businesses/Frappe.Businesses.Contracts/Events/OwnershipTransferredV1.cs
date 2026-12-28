using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>A business has another primary owner. Whoever was before is still an owner. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="PreviousOwnerId">The account of whoever was the primary owner.</param>
/// <param name="PrimaryOwnerId">The account of whoever is now.</param>
/// <param name="TransferredAt">When.</param>
[Event("businesses.business.ownership_transferred")]
public sealed record OwnershipTransferredV1(
    Guid BusinessId,
    Guid PreviousOwnerId,
    Guid PrimaryOwnerId,
    DateTimeOffset TransferredAt
) : IIntegrationEvent;
