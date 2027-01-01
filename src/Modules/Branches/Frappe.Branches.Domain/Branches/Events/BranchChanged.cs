using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>
/// Somebody changed what a branch is. Of one in preparation nobody is told: only its owners
/// know of it.
/// </summary>
internal sealed record BranchChanged(BranchId BranchId, DateTimeOffset ChangedAt, BranchFacts Branch) : IDomainEvent;
