using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.RestoreStop;

/// <summary>A food truck goes, again, one day of a weekly stop that was cancelled.</summary>
[Permission(BranchPermissions.EditSchedule)]
[VersionOf<Schedule>]
internal sealed record RestoreStop(BranchId BranchId, StopId StopId, DateOnly Date) : ICommand<Result>;
