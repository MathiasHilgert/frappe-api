using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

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

    /// <summary>The normal week. None until somebody loads it, and for a food truck.</summary>
    [Auditable]
    public Hours? Hours { get; private set; }

    /// <summary>The one of its city, from the last rule on.</summary>
    public LocalZone Zone => LastRule.Zone;

    private DayRule LastRule => _rules.MaxBy(rule => rule.From)!;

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
    public void MoveTo(LocalZone zone, bool isInService, DateTimeOffset now)
    {
        if (Zone == zone)
            return;

        Follow(AsTimetable(hasStops: false).DayOf(now).AddDays(1), zone, LastRule.EndsAt);
        Tell(isInService, now);
    }

    /// <summary>Everything that says when it is open.</summary>
    /// <param name="hasStops">Whether it is a food truck, which its type says.</param>
    public Timetable AsTimetable(bool hasStops) =>
        new(hasStops, _rules, Hours, Next: null, new Dictionary<DateOnly, DayPlan>(), [], [], []);

    /// <summary>Whether it opens on some day for one of these ways of serving, which a branch needs to be in service.</summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers) => Hours?.OpensFor(offers) is true;

    /// <summary>The normal week from now on, whole.</summary>
    /// <param name="hours">The week.</param>
    /// <param name="hasStops">Whether it is of a food truck, which has none.</param>
    /// <param name="isInService">Whether its branch works, so it keeps hours on some day.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="now">The instant.</param>
    public Result Plan(
        Hours hours,
        bool hasStops,
        bool isInService,
        IReadOnlyCollection<Service> offers,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(hours);
        var accepted = AsTimetable(hasStops).Accepts(hours);
        if (accepted.IsFailure)
            return accepted;

        if (isInService && !hours.OpensFor(offers))
            return BranchErrors.RequiredInService;

        if (hours.Equals(Hours))
            return Result.Success;

        Hours = hours;
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>The hour its day of work ends, from the next one on: what is sold tonight is of the day it was going to be of.</summary>
    public Result EndDayAt(TimeOnly end, bool hasStops, bool isInService, DateTimeOffset now)
    {
        if (end > DayRule.LatestEnd)
            return TimetableErrors.DayEndTooLate;

        if (end == LastRule.EndsAt)
            return Result.Success;

        var timetable = AsTimetable(hasStops);
        DayRule rule = new(timetable.DayOf(now).AddDays(1), Zone, end);
        var accepted = timetable.Accepts(rule);
        if (accepted.IsFailure)
            return accepted;

        Follow(rule.From, rule.Zone, rule.EndsAt);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>Its branch begins to work: other modules hear when it is open, with what they hear of the branch.</summary>
    public void Launch(DateTimeOffset now) => Tell(isInService: true, now);

    /// <summary>One rule for each day: a second change of the same day takes the place of the first, or undoes it.</summary>
    private void Follow(DateOnly from, LocalZone zone, TimeOnly endsAt)
    {
        _rules.RemoveAll(rule => rule.From >= from);
        if (_rules.Count == 0 || LastRule.Zone != zone || LastRule.EndsAt != endsAt)
            _rules.Add(new(from, zone, endsAt));
    }

    private void Tell(bool isInService, DateTimeOffset now)
    {
        if (isInService)
            Raise(new ScheduleChanged(Id, now, new([.. _rules.OrderBy(rule => rule.From)], Hours)));
    }
}
