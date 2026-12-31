using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules.Events;

/// <summary>Something that was loaded about the time of a branch is another.</summary>
internal sealed record ScheduleChanged(BranchId BranchId, DateTimeOffset ChangedAt) : IDomainEvent;
