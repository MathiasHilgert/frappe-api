using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules.Events;

/// <summary>
/// Something was paused, opened outside its hours, or ended before its time. One that ends when it said it would tells nothing:
/// everybody knew until when.
/// </summary>
internal sealed record ScheduleLiveChanged(BranchId BranchId, DateTimeOffset ChangedAt, ScheduleFacts Schedule)
    : IDomainEvent;
