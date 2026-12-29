using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Everything loaded about the time of a branch. It changes apart from the branch, with a version of its own.</summary>
/// <param name="TimeZone">The IANA time zone that every hour of it is in.</param>
/// <param name="DayEndsAt">Until what hour of the next day what it sells is of the day before.</param>
/// <param name="NextDayRule">What changes of those two from a day to come; none when nothing does.</param>
/// <param name="Hours">The normal week. None while nobody loaded it, and for a food truck.</param>
/// <param name="SpecialDates">The days that are not like the others, from today on.</param>
/// <param name="Live">What was paused, or opened outside its hours, and goes on.</param>
/// <param name="Version">What a change of its hours sends back.</param>
internal sealed record ShownSchedule(
    string TimeZone,
    string DayEndsAt,
    ShownDayRule? NextDayRule,
    ShownHours? Hours,
    IReadOnlyList<ShownDate> SpecialDates,
    IReadOnlyList<LiveChangeResponse> Live,
    long Version
)
{
    public static ShownSchedule Of(Schedule schedule, DateTimeOffset now, long version)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var timetable = schedule.AsTimetable(hasStops: false);
        var today = timetable.DayOf(now);
        var (rule, next) = (timetable.RuleOf(today), schedule.Rules.FirstOrDefault(rule => rule.From > today));
        return new(
            rule.Zone.Value,
            ShownShift.Text(rule.EndsAt),
            next is null ? null : ShownDayRule.Of(next),
            ShownHours.Of(schedule.Hours),
            [.. schedule.Dates.Where(date => date.Day >= today).OrderBy(date => date.Day).Select(ShownDate.Of)],
            [
                .. schedule
                    .Live.Where(change => change.IsInForceAt(now))
                    .OrderBy(change => change.From)
                    .Select(change => LiveChangeResponse.Of(change, timetable)),
            ],
            version
        );
    }
}
