using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// A branch, or one way it serves, was paused or opened outside its hours, or that was ended before its time. Only the
/// newest one of a branch matters. Closing a branch for good ends what was on, and that may arrive after its
/// <see cref="BranchClosedV1"/>.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ChangedAt">When.</param>
/// <param name="Schedule">Everything loaded about its time now, whole.</param>
[Event("branches.schedule.live_changed")]
public sealed record ScheduleLiveChangedV1(Guid BranchId, DateTimeOffset ChangedAt, ScheduleData Schedule)
    : IIntegrationEvent;
