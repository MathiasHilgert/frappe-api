using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.business.ownership_transferred")]
internal sealed record OwnershipTransferred(
    BusinessId BusinessId,
    PersonId PreviousOwnerId,
    PersonId PrimaryOwnerId,
    DateTimeOffset TransferredAt
) : IDomainEvent;
