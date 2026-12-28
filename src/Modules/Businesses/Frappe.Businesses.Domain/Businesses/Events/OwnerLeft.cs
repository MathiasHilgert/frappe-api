using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

internal sealed record OwnerLeft(BusinessId BusinessId, PersonId PersonId, DateTimeOffset LeftAt) : IDomainEvent;
