using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnershipTransferOffered(
    BusinessId BusinessId,
    PersonId OfferedBy,
    PersonId PersonId,
    DateTimeOffset OfferedAt,
    DateTimeOffset ExpiresAt
) : IDomainEvent;
