using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>A day that is not like the others.</summary>
/// <param name="Date">The day of work, with its small hours.</param>
/// <param name="Hours">When the branch is open on it.</param>
/// <param name="Services">What each way of serving has of its own that day; none of the ones that follow the branch.</param>
/// <param name="Reason">Why it is closed, when somebody said it: a code of <c>/v1/branch-options</c>.</param>
internal sealed record ShownDate(DateOnly Date, ShownDay Hours, ShownServicesDay Services, string? Reason)
{
    public static ShownDate Of(SpecialDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        return new(
            date.Day,
            ShownDay.Of(date.Plan.Branch),
            ShownServicesDay.Of(date.Plan.Services),
            date.Reason?.Value
        );
    }
}
