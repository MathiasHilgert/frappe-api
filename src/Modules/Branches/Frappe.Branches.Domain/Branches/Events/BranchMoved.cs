using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch in service is somewhere else, and it is the same branch.</summary>
[Metric("branches.branch.moved", Labels = [nameof(FoundBy)])]
internal sealed record BranchMoved(BranchId BranchId, AddressSource FoundBy, DateTimeOffset MovedAt) : IDomainEvent;
