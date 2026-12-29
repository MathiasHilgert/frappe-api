using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearSpecialDate;

/// <summary>Makes a date as any other again.</summary>
[Permission(BranchPermissions.EditSchedule)]
[VersionOf<Schedule>]
internal sealed record ClearSpecialDate(BranchId BranchId, DateOnly Date) : ICommand<Result>;
