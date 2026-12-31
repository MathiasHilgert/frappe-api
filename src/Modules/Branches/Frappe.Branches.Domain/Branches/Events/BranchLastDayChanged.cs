using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch that works has a last day, another one, or none any more.</summary>
internal sealed record BranchLastDayChanged(BranchId BranchId, DateTimeOffset ChangedAt, BranchFacts Branch)
    : IDomainEvent;
