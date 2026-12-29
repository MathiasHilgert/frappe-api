using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetDayEnd;

/// <summary>Says until what hour of the next day what a branch sells is of the day before.</summary>
[Permission(BranchPermissions.EditSchedule)]
[VersionOf<Schedule>]
internal sealed record SetDayEnd(BranchId BranchId, TimeOnly EndsAt) : ICommand<Result>;
