using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules.Events;

/// <summary>
/// The time of a branch that works is another, or it has just begun to work. Of one in preparation nobody is told.
/// </summary>
internal sealed record ScheduleChanged(BranchId BranchId, DateTimeOffset ChangedAt, ScheduleFacts Schedule)
    : IDomainEvent;
