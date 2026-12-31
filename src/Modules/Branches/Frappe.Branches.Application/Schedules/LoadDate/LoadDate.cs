using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.LoadDate;

/// <summary>Says what several branches do on a date. Each one keeps its own from then on.</summary>
[Permission(BranchPermissions.EditSchedule)]
internal sealed record LoadDate(IReadOnlyList<BranchId> BranchIds, SpecialDate Date, Loading Loading)
    : ICommand<Result<GroupResponse>>;
