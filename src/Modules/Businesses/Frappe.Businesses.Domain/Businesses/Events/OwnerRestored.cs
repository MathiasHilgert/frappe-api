using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>Support put back somebody who was taken out of their own business.</summary>
internal sealed record OwnerRestored(BusinessId BusinessId, PersonId PersonId, DateTimeOffset RestoredAt)
    : IDomainEvent;
