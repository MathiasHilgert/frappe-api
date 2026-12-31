using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch was closed for good, by its owner or because its last day ended.</summary>
[Metric("branches.branch.closed")]
internal sealed record BranchClosed(BranchId BranchId, DateTimeOffset ClosedAt, BranchFacts Branch) : IDomainEvent;
