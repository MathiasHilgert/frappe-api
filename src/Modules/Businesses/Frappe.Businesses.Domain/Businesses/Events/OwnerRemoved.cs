using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnerRemoved(
    BusinessId BusinessId,
    PersonId PersonId,
    PersonId RemovedBy,
    DateTimeOffset RemovedAt
) : IDomainEvent;
