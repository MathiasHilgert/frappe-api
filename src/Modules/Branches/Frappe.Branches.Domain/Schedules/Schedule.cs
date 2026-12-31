using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// Everything about the time of a branch, whose id it has. It is apart from what the branch says of itself, with a version of its own, so
/// whoever changes the hours of a Saturday never stops whoever writes the description.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class Schedule : AggregateRoot<BranchId>
{
    private readonly List<DayRule> _rules = [];

    private Schedule(BranchId id)
        : base(id) { }

    /// <summary>In which zone it is and when its day of work ends, each from a day on.</summary>
    public IReadOnlyList<DayRule> Rules => _rules;

    /// <summary>The one of its city, from the last rule on.</summary>
    public LocalZone Zone => _rules.MaxBy(rule => rule.From)!.Zone;

    /// <summary>The one of a new branch: no hours yet, in the zone of its city and with the usual end of the day.</summary>
    public static Schedule Of(BranchId branch, LocalZone zone, DateTimeOffset now)
    {
        var schedule = new Schedule(branch);

        // Before the end of the day it is still the day of work of yesterday.
        var today = DateOnly.FromDateTime(zone.ClockAt(now).Add(-DayRule.UsualEnd.ToTimeSpan()));
        schedule._rules.Add(new(today, zone, DayRule.UsualEnd));
        return schedule;
    }

    /// <summary>The city of a branch that never worked is in this zone: there is no day of work behind to respect.</summary>
    public void StartIn(LocalZone zone)
    {
        if (Zone == zone)
            return;

        DayRule[] rules = [.. _rules.Select(rule => rule with { Zone = zone })];
        _rules.Clear();
        _rules.AddRange(rules);
    }

    /// <summary>
    /// Another zone from the next day of work on: the one of today ends at the hour it had, and what was sold until then is of
    /// the days it was of.
    /// </summary>
    public void MoveTo(LocalZone zone, DateTimeOffset now)
    {
        if (Zone == zone)
            return;

        var next = DayOf(now).AddDays(1);
        var endsAt = _rules.MaxBy(rule => rule.From)!.EndsAt;
        _rules.RemoveAll(rule => rule.From >= next);
        _rules.Add(new(next, zone, endsAt));
    }

    /// <summary>The day of work an instant is of.</summary>
    private DateOnly DayOf(DateTimeOffset instant) =>
        new Timetable(
            OpensOnlyAtStops: false,
            _rules,
            Hours: null,
            Next: null,
            new Dictionary<DateOnly, DayPlan>(),
            [],
            [],
            []
        ).DayOf(instant);
}
