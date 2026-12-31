using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.HideStop;

/// <summary>
/// Leaves others with the hours and the city of a stop. Nothing ever stops it: its place may be somebody's home.
/// </summary>
[Permission(BranchPermissions.EditSchedule), EvenWhenStopped]
[VersionOf<Schedule>]
internal sealed record HideStop(BranchId BranchId, StopId StopId) : ICommand<Result>;
