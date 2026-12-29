using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>Somebody changed what the branch is, or what it says of itself.</summary>
internal sealed record BranchChanged(BranchId BranchId, DateTimeOffset ChangedAt) : IDomainEvent;
