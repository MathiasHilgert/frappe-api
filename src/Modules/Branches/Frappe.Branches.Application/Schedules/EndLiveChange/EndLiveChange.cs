using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.EndLiveChange;

/// <summary>Ends a pause, or an extra opening, before its time.</summary>
[Permission(BranchPermissions.PauseSchedule)]
internal sealed record EndLiveChange(BranchId BranchId, LiveChangeId ChangeId, bool IsOpen) : ICommand<Result>;
