using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.ClearStop;

/// <summary>A food truck goes there no more. A weekly stop that began ends yesterday.</summary>
[Permission(BranchPermissions.EditSchedule)]
[VersionOf<Schedule>]
internal sealed record ClearStop(BranchId BranchId, StopId StopId) : ICommand<Result>;
