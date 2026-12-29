using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.PauseBranch;

/// <summary>Pauses a branch that works, or one way it serves. It comes back by itself.</summary>
[Permission(BranchPermissions.PauseSchedule)]
internal sealed record PauseBranch(BranchId BranchId, LiveScope Scope, LiveEnd Until, ClosingReasonCode? Reason)
    : ICommand<Result<LiveChangeResponse>>;
