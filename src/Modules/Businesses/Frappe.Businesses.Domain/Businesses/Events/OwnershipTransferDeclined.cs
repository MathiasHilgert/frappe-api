using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnershipTransferDeclined(BusinessId BusinessId, PersonId PersonId, DateTimeOffset DeclinedAt)
    : IDomainEvent;
