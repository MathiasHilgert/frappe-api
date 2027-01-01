using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Profiles.Events;

/// <summary>
/// What a branch that works tells of itself is another, or it has just begun to work. Of one in preparation nobody is
/// told.
/// </summary>
internal sealed record BranchProfileChanged(BranchId BranchId, DateTimeOffset ChangedAt, BranchProfileFacts Profile)
    : IDomainEvent;
