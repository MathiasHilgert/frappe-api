using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.OpenBranchNow;

/// <summary>Opens a branch that works outside its hours, or one way it serves. It closes by itself.</summary>
[Permission(BranchPermissions.PauseSchedule)]
internal sealed record OpenBranchNow(BranchId BranchId, LiveScope Scope, LiveEnd Until)
    : ICommand<Result<LiveChangeResponse>>;
