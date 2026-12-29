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
    /// <summary>How many dates it may have from today on.</summary>
    public const int MaxDates = 100;

    /// <summary>
    /// How long a date that passed is kept, and what was changed at the moment. Nothing asks for them later, and the audit says
    /// what there was.
    /// </summary>
    private const int DaysOfAPassedDate = 60;
    private const int DaysOfAnEndedChange = 2;

    private readonly List<DayRule> _rules = [];
    private readonly List<SpecialDate> _dates = [];
    private readonly List<LiveChange> _live = [];

    private Schedule(BranchId id)
        : base(id) { }

    /// <summary>In which zone it is and when its day of work ends, each from a day on.</summary>
    public IReadOnlyList<DayRule> Rules => _rules;

    /// <summary>The days that are not like the others.</summary>
    public IReadOnlyList<SpecialDate> Dates => _dates;

    /// <summary>What somebody changed at the moment, and what ended a little while ago.</summary>
    public IReadOnlyList<LiveChange> Live => _live;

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
        new(hasStops, _rules, Hours, Next: null, _dates.ToDictionary(date => date.Day), [], [], _live);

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

    /// <summary>Says what a day is like, whole, in place of what was said of it before.</summary>
    public Result Load(SpecialDate date, bool hasStops, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(date);
        var timetable = AsTimetable(hasStops);
        var today = timetable.DayOf(now);
        if (date.Day < today)
            return TimetableErrors.DatePassed;

        if (date.Day > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var before = _dates.Find(one => one.Day == date.Day);
        if (date.Equals(before))
            return Result.Success;

        if (before is null && _dates.Count(one => one.Day >= today) >= MaxDates)
            return TimetableErrors.TooManyDates;

        var accepted = timetable.Accepts(date);
        if (accepted.IsFailure)
            return accepted;

        _dates.RemoveAll(one => one.Day == date.Day || one.Day < today.AddDays(-DaysOfAPassedDate));
        _dates.Add(date);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>That day is as any other again.</summary>
    public Result Unload(DateOnly day, bool isInService, DateTimeOffset now)
    {
        if (day < AsTimetable(hasStops: false).DayOf(now))
            return TimetableErrors.DatePassed;

        if (_dates.RemoveAll(date => date.Day == day) > 0)
            Tell(isInService, now);

        return Result.Success;
    }

    /// <summary>
    /// Pauses the branch, or one way it serves, or opens it outside its hours. It ends by itself with the day of work at the
    /// latest, and takes the place of the one of the same scope that was in force.
    /// </summary>
    /// <param name="change">What is changed, since now.</param>
    /// <param name="hasStops">Whether it is of a food truck, which is never open without a place.</param>
    /// <param name="now">The instant.</param>
    /// <returns>The change as it was kept.</returns>
    public Result<LiveChange> Change(LiveChange change, bool hasStops, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        var timetable = AsTimetable(hasStops);
        if (change.Until <= now || change.Until > timetable.BoundsOf(timetable.DayOf(now)).End)
            return TimetableErrors.LiveTooLate;

        if (hasStops && change.IsOpen)
            return TimetableErrors.NeedsAPlace;

        // The last thing that was done wins, and the clock of another server may be a little ahead: it begins after all there is.
        if (_live.Count > 0 && _live.Max(before => before.From) is var last && last >= change.From)
            change = change with { From = last.AddMicroseconds(1) };

        EndWhere(before => before.Service == change.Service, now);
        _live.RemoveAll(before => before.End < now.AddDays(-DaysOfAnEndedChange));
        _live.Add(change);
        if (!change.IsOpen)
            Raise(new SchedulePaused(Id, LiveScopes.ScopeOf(change.Service), now));

        Raise(new ScheduleLiveChanged(Id, now, FactsAt(change.From)));
        return change;
    }

    /// <summary>Ends a pause, or an extra opening, before its time. One that is over already stays as it was.</summary>
    public Result End(LiveChangeId id, bool isOpen, DateTimeOffset now)
    {
        if (!_live.Exists(change => change.Id == id && change.IsOpen == isOpen))
            return TimetableErrors.LiveNotFound;

        if (EndWhere(change => change.Id == id, now))
            Raise(new ScheduleLiveChanged(Id, now, FactsAt(now)));

        return Result.Success;
    }

    /// <summary>Its branch is closed for good: nothing that was changed at the moment waits for it to come back.</summary>
    public void EndAll(DateTimeOffset now) => EndWhere(_ => true, now);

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
            Raise(new ScheduleChanged(Id, now, FactsAt(now)));
    }

    private ScheduleFacts FactsAt(DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        return new(
            [.. _rules.OrderBy(rule => rule.From)],
            Hours,
            [.. _dates.Where(date => date.Day >= today).OrderBy(date => date.Day)],
            [.. _live.Where(change => change.IsInForceAt(now)).OrderBy(change => change.From)]
        );
    }

    /// <summary>
    /// Ends the ones of these that go on. It says whether there was any. One that somebody began while this one waited for its turn
    /// may begin after now: it ends where it begins.
    /// </summary>
    private bool EndWhere(Predicate<LiveChange> isIt, DateTimeOffset now)
    {
        var ended = 0;
        for (var index = 0; index < _live.Count; index++)
        {
            var change = _live[index];
            if (change.End <= now || change.End <= change.From || !isIt(change))
                continue;

            _live[index] = change with { EndedAt = change.From > now ? change.From : now };
            ended++;
        }

        return ended > 0;
    }
}
