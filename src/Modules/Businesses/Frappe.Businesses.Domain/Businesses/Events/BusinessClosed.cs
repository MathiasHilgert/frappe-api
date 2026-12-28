using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

[Metric("businesses.business.closed")]
internal sealed record BusinessClosed(
    BusinessId BusinessId,
    PersonId ClosedBy,
    DateTimeOffset ClosedAt,
    DateTimeOffset ClosesOn
) : IDomainEvent;
