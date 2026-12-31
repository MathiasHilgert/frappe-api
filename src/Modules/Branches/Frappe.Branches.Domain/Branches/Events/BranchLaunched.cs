using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch was put in service: from now on other modules hear of it.</summary>
[Metric("branches.branch.launched")]
internal sealed record BranchLaunched(BranchId BranchId, DateTimeOffset LaunchedAt, BranchFacts Branch) : IDomainEvent;
