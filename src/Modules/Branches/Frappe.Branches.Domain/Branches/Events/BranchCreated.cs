using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch is in preparation.</summary>
[Metric("branches.branch.created")]
internal sealed record BranchCreated(BranchId BranchId, DateTimeOffset CreatedAt) : IDomainEvent;
