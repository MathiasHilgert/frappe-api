using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.business.reopened")]
internal sealed record BusinessReopened(BusinessId BusinessId, PersonId ReopenedBy, DateTimeOffset ReopenedAt)
    : IDomainEvent;
