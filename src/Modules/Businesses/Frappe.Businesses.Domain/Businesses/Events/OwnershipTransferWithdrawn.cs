using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnershipTransferWithdrawn(BusinessId BusinessId, PersonId PersonId, DateTimeOffset WithdrawnAt)
    : IDomainEvent;
