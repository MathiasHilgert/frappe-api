using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// In which zone a branch is and when its day of work ends, each from a day on. It has no list of its own: it changes
/// the rules of its schedule, which is whom everybody asks, and who tells the others.
/// </summary>
/// <param name="rules">The rules of the schedule.</param>
internal sealed class DayRules(List<DayRule> rules)
{
    /// <summary>The one that whatever is loaded now has to follow.</summary>
    public DayRule Last => rules.MaxBy(rule => rule.From)!;

    /// <summary>
    /// One rule for each day: a second change of the same day takes the place of the first, or undoes it.
    /// </summary>
    public void Follow(DateOnly from, LocalZone zone, TimeOnly endsAt)
    {
        rules.RemoveAll(rule => rule.From >= from);
        if (rules.Count == 0 || Last.Zone != zone || Last.EndsAt != endsAt)
            rules.Add(new(from, zone, endsAt));
    }

    /// <summary>It was always in this zone: there is no day of work behind to respect.</summary>
    public void StartIn(LocalZone zone)
    {
        if (Last.Zone == zone)
            return;

        DayRule[] moved = [.. rules.Select(rule => rule with { Zone = zone })];
        rules.Clear();
        rules.AddRange(moved);
    }

    /// <summary>
    /// Another zone from the next day of work on: the one of today ends at the hour it had. It says whether it was
    /// another one.
    /// </summary>
    public bool MoveTo(LocalZone zone, DateOnly today)
    {
        if (Last.Zone == zone)
            return false;

        Follow(today.AddDays(1), zone, Last.EndsAt);
        return true;
    }

    /// <summary>
    /// The hour the day of work ends, from the next one on: what is sold tonight is of the day it was going to be of.
    /// It says whether it was another one.
    /// </summary>
    public Result<bool> EndDayAt(TimeOnly end, Timetable timetable, DateTimeOffset now)
    {
        if (end > DayRule.LatestEnd)
            return TimetableErrors.DayEndTooLate;

        if (end == Last.EndsAt)
            return false;

        DayRule rule = new(timetable.DayOf(now).AddDays(1), Last.Zone, end);
        var accepted = timetable.Accepts(rule);
        if (accepted.IsFailure)
            return accepted.Error;

        Follow(rule.From, rule.Zone, rule.EndsAt);
        return true;
    }
}
