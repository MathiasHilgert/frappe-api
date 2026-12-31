using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch became a food truck, or stopped being one. It is the same branch.</summary>
[Metric("branches.branch.converted", Labels = [nameof(IsFoodTruck)])]
internal sealed record BranchConverted(BranchId BranchId, bool IsFoodTruck, DateTimeOffset ConvertedAt) : IDomainEvent;
