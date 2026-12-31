using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.LoadPeriod;

/// <summary>Says what several branches do some days in a row. Each one keeps its own from then on.</summary>
[Permission(BranchPermissions.EditSchedule)]
internal sealed record LoadPeriod(IReadOnlyList<BranchId> BranchIds, Period Period, Loading Loading)
    : ICommand<Result<GroupResponse>>;
