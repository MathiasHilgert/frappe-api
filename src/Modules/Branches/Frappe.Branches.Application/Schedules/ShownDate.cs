using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>A day that is not like the others.</summary>
/// <param name="Date">The day of work, with its small hours.</param>
/// <param name="Hours">When the branch is open on it.</param>
/// <param name="Services">What each way of serving has of its own that day; none of the ones that follow the
/// branch.</param>
/// <param name="Reason">Why it is closed, when somebody said it: a code of <c>/v1/branch-options</c>.</param>
/// <param name="Holiday">The holiday it answers; none when somebody just loaded the day.</param>
/// <param name="NeedsReview">Whether that holiday is kept another day now, or not where the branch moved to. It stays
/// as it was until somebody loads it again.</param>
internal sealed record ShownDate(
    DateOnly Date,
    ShownDay Hours,
    ShownServicesDay Services,
    string? Reason,
    ShownHolidayName? Holiday,
    bool NeedsReview
)
{
    public static ShownDate Of(SpecialDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        return new(
            date.Day,
            ShownDay.Of(date.Plan.Branch),
            ShownServicesDay.Of(date.Plan.Services),
            date.Reason?.Value,
            date.Answers is { } holiday ? new(holiday.Calendar, holiday.Key) : null,
            date.NeedsReview
        );
    }
}
