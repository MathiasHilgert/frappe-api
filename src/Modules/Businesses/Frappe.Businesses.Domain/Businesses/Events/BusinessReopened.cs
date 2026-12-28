using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>It works again. Whoever opened it is none when support brought it back.</summary>
[Metric("businesses.business.reopened")]
internal sealed record BusinessReopened(BusinessId BusinessId, PersonId? ReopenedBy, DateTimeOffset ReopenedAt)
    : IDomainEvent;
