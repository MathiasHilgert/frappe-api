using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Schedules;

/// <summary>
/// Everything loaded about the time of a branch. It changes apart from the branch, with a version of its own.
/// </summary>
/// <param name="TimeZone">The IANA time zone that every hour of it is in.</param>
/// <param name="DayEndsAt">Until what hour of the next day what it sells is of the day before.</param>
/// <param name="NextDayRule">What changes of those two from a day to come; none when nothing does.</param>
/// <param name="Hours">The normal week. None while nobody loaded it, and for a food truck.</param>
/// <param name="NextHours">The normal week from a day to come on; none when nothing changes.</param>
/// <param name="Periods">Days in a row that are closed or have hours of their own, and did not end yet.</param>
/// <param name="SpecialDates">The days that are not like the others, from today on.</param>
/// <param name="Stops">Where a food truck still goes, the next one first, and last the ones with every day cancelled.
/// None for the rest.</param>
/// <param name="Live">What was paused, or opened outside its hours, and goes on.</param>
/// <param name="Version">What a change of its hours sends back.</param>
internal sealed record ShownSchedule(
    string TimeZone,
    string DayEndsAt,
    ShownDayRule? NextDayRule,
    ShownHours? Hours,
    ShownNextHours? NextHours,
    IReadOnlyList<ShownPeriod> Periods,
    IReadOnlyList<ShownDate> SpecialDates,
    IReadOnlyList<ShownStop> Stops,
    IReadOnlyList<LiveChangeResponse> Live,
    long Version
)
{
    public static ShownSchedule Of(
        Schedule schedule,
        IReadOnlyDictionary<string, string> names,
        DateTimeOffset now,
        long version
    )
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var timetable = schedule.AsTimetable(hasStops: false);
        var today = timetable.DayOf(now);
        var (rule, nextRule) = (timetable.RuleOf(today), schedule.Rules.FirstOrDefault(rule => rule.From > today));

        var (hours, next) = schedule.HoursOn(today);
        var ahead = next is null ? null : new ShownNextHours(next.From, ShownHours.Of(next.Hours)!);
        var periods = schedule
            .Periods.Where(period => !(period.LastDay < today))
            .OrderBy(period => period.FirstDay)
            .Select(ShownPeriod.Of);
        var dates = schedule.Dates.Where(date => date.Day >= today).OrderBy(date => date.Day).Select(ShownDate.Of);
        var stops = schedule.StopsToLoad(now).Select(stop => ShownStop.Of(stop, today, names));
        var live = schedule
            .Live.Where(change => change.IsInForceAt(now))
            .OrderBy(change => change.From)
            .Select(change => LiveChangeResponse.Of(change, timetable));
        return new(
            rule.Zone.Value,
            ShownShift.Text(rule.EndsAt),
            nextRule is null ? null : ShownDayRule.Of(nextRule),
            ShownHours.Of(hours),
            ahead,
            [.. periods],
            [.. dates],
            [.. stops],
            [.. live],
            version
        );
    }
}
