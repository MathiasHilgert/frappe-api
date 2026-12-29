using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules.Events;

/// <summary>Somebody paused a branch, or one way it serves.</summary>
[Metric("branches.schedule.paused", Labels = [nameof(Scope)])]
internal sealed record SchedulePaused(BranchId BranchId, LiveScope Scope, DateTimeOffset PausedAt) : IDomainEvent;
