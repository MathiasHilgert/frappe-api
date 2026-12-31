using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AnswerHoliday;

/// <summary>Says what some branches do on a holiday, also before anybody asked.</summary>
/// <param name="Holiday">The holiday, on the day it is kept.</param>
/// <param name="BranchIds">The branches.</param>
/// <param name="Answer">What they do.</param>
/// <param name="Plan">What is open that day; none when they open as usual.</param>
/// <param name="Loading">What is done with a day that somebody loaded by hand, or for another holiday.</param>
[Permission(BranchPermissions.EditSchedule)]
internal sealed record AnswerHoliday(
    Holiday Holiday,
    IReadOnlyList<BranchId> BranchIds,
    HolidayAnswer Answer,
    DayPlan? Plan,
    Loading Loading
) : ICommand<Result<GroupResponse>>;
