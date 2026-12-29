using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules.Events;

/// <summary>Somebody closed a branch for a while, and did not say until when.</summary>
[Metric("branches.schedule.closed_without_end")]
internal sealed record ScheduleClosedWithoutEnd(BranchId BranchId, DateTimeOffset ClosedAt) : IDomainEvent;
