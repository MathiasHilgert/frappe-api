using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetHours;

/// <summary>Says when a branch is open in a normal week, whole: what is not in it is no longer there.</summary>
[Permission(BranchPermissions.EditSchedule)]
[VersionOf<Schedule>]
internal sealed record SetHours(BranchId BranchId, Hours Hours) : ICommand<Result>;
