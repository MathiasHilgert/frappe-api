using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// The time of a branch that works changed, or it was just put in service. Of a closed one it is told that the place of a stop was hidden.
/// Only the newest one of a branch matters.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ChangedAt">When.</param>
/// <param name="Schedule">Everything loaded about its time now, whole.</param>
[Event("branches.schedule.changed")]
public sealed record ScheduleChangedV1(Guid BranchId, DateTimeOffset ChangedAt, ScheduleData Schedule)
    : IIntegrationEvent;
