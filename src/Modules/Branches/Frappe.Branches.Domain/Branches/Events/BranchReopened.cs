using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch that was closed for good is in preparation again.</summary>
[Metric("branches.branch.reopened")]
internal sealed record BranchReopened(BranchId BranchId, DateTimeOffset ReopenedAt) : IDomainEvent;
