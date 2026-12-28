using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.business.created")]
internal sealed record BusinessCreated(BusinessId BusinessId, PersonId PrimaryOwnerId, DateTimeOffset CreatedAt)
    : IDomainEvent;
