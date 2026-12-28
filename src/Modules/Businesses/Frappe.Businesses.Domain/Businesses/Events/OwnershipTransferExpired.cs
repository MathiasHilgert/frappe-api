using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnershipTransferExpired(BusinessId BusinessId, PersonId PersonId, DateTimeOffset ExpiredAt)
    : IDomainEvent;
