using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Openings;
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
    /// <summary>How many periods it may have that did not end yet.</summary>
    public const int MaxPeriods = 10;

    /// <summary>How many stops of every week a food truck may have.</summary>
    public const int MaxWeeklyStops = 20;

    /// <summary>How many stops of a single date it may have ahead.</summary>
    public const int MaxSingleStops = 100;

    /// <summary>How many dates it may have from today on.</summary>
    public const int MaxDates = 100;

    /// <summary>
    /// How long a date that passed is kept, and what was changed at the moment. Nothing asks for them later, and the audit says
    /// what there was.
    /// </summary>
    private const int DaysOfWhatPassed = 60;
    private const int DaysOfAnEndedChange = 2;

    private readonly List<DayRule> _rules = [];
    private readonly List<SpecialDate> _dates = [];
    private readonly List<Period> _periods = [];
    private readonly List<Stop> _stops = [];
    private readonly List<LiveChange> _live = [];

    private Schedule(BranchId id)
        : base(id) { }

    /// <summary>In which zone it is and when its day of work ends, each from a day on.</summary>
    public IReadOnlyList<DayRule> Rules => _rules;

    /// <summary>The days that are not like the others.</summary>
    public IReadOnlyList<SpecialDate> Dates => _dates;

    /// <summary>Days in a row that are closed or have hours of their own.</summary>
    public IReadOnlyList<Period> Periods => _periods;

    /// <summary>Where a food truck goes, and when.</summary>
    public IReadOnlyList<Stop> Stops => _stops;

    /// <summary>What somebody changed at the moment, and what ended a little while ago.</summary>
    public IReadOnlyList<LiveChange> Live => _live;

    /// <summary>The normal week. None until somebody loads it, and for a food truck.</summary>
    [Auditable]
    public Hours? Hours { get; private set; }

    /// <summary>The normal week from a day to come on. None when nothing changes.</summary>
    [Auditable]
    public Hours? NextHours { get; private set; }

    /// <summary>The first day the next hours count for.</summary>
    public DateOnly? NextHoursFrom { get; private set; }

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

    /// <summary>
    /// The one of a new branch that is like another one: its normal week, the one that is about to count and when its day ends,
    /// in the zone of the new city. Its dates, its periods and what was paused are of that other one.
    /// </summary>
    public static Schedule Like(Schedule other, BranchId branch, LocalZone zone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(other);
        var schedule = Of(branch, zone, now);
        schedule._rules[0] = schedule._rules[0] with { EndsAt = other.LastRule.EndsAt };
        (schedule.Hours, schedule.NextHours, schedule.NextHoursFrom) = (
            other.Hours,
            other.NextHours,
            other.NextHoursFrom
        );
        schedule.TakeNextHours(schedule._rules[0].From);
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
        new(
            hasStops,
            _rules,
            Hours,
            NextHours is { } next && NextHoursFrom is { } from ? new(next, from) : null,
            _dates.ToDictionary(date => date.Day),
            _periods,
            _stops,
            _live
        );

    /// <summary>
    /// The normal week of a day of work, and the one that is still ahead of it: once their day came the next hours are the normal
    /// ones, though nobody touched them.
    /// </summary>
    public (Hours? Hours, NextHours? Next) HoursOn(DateOnly today)
    {
        if (NextHours is not { } next || NextHoursFrom is not { } from)
            return (Hours, null);

        return from <= today ? (next, null) : (Hours, new(next, from));
    }

    /// <summary>What other modules hear of it at an instant.</summary>
    public ScheduleFacts FactsAt(DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        var (hours, next) = HoursOn(today);

        // The clock of another server may be a little ahead: what somebody did there before this is done.
        var latest = _live.Select(change => change.EndedAt ?? change.From).Append(now).Max();
        return new(
            [.. _rules.OrderBy(rule => rule.From)],
            hours,
            next,
            [.. _periods.Where(period => !(period.LastDay < today)).OrderBy(period => period.FirstDay)],
            StopsFrom(today),
            [.. _dates.Where(date => date.Day >= today).OrderBy(date => date.Day)],
            [.. _live.Where(change => change.IsInForceAt(latest)).OrderBy(change => change.From)]
        );
    }

    /// <summary>
    /// Whether it opens on some day for one of these ways of serving, which a branch needs to be in service: with the hours of a day
    /// of work, and with the ones that are still ahead of it.
    /// </summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers, DateOnly today)
    {
        var (hours, next) = HoursOn(today);
        return (hours ?? next?.Hours)?.OpensFor(offers) is true && (next?.Hours ?? hours)!.OpensFor(offers);
    }

    /// <summary>
    /// The stops that a food truck still goes to, which it needs to be in service. One of today that is over is not one of them.
    /// </summary>
    public IReadOnlyList<Stop> StopsAhead(DateTimeOffset now)
    {
        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        return
        [
            .. _stops.Where(stop => stop.NextOn(timetable.IsOver(stop, now) ? today.AddDays(1) : today) is not null),
        ];
    }

    /// <summary>
    /// The stops of a day of work or later, the next one first. A branch with hours of its own goes nowhere, though the stops of when it was a
    /// food truck stay written.
    /// </summary>
    public IReadOnlyList<Stop> StopsFrom(DateOnly today) =>
        [
            .. _stops
                .Where(stop => HoursOn(today) is (null, null) && stop.NextOn(today) is not null)
                .OrderBy(stop => stop.NextOn(today))
                .ThenBy(stop => stop.Shift.StartMinute),
        ];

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

        var today = AsTimetable(hasStops).DayOf(now);
        TakeNextHours(today);
        if (hours.Equals(Hours))
            return Result.Success;

        var loaded = (AsTimetable(hasStops) with { Hours = hours }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        Hours = hours;
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>The normal week from a day to come on. There is one at a time: these take the place of the ones there were.</summary>
    /// <param name="next">The week, and its first day.</param>
    /// <param name="hasStops">Whether it is of a food truck, which has none.</param>
    /// <param name="isInService">Whether its branch works, so it keeps hours on some day.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="now">The instant.</param>
    public Result PlanNext(
        NextHours next,
        bool hasStops,
        bool isInService,
        IReadOnlyCollection<Service> offers,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(next);
        var timetable = AsTimetable(hasStops);
        var today = timetable.DayOf(now);
        if (next.From <= today)
            return TimetableErrors.NextHoursNotAhead;

        if (next.From > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var accepted = timetable.Accepts(next.Hours);
        if (accepted.IsFailure)
            return accepted;

        if (isInService && !next.Hours.OpensFor(offers))
            return BranchErrors.RequiredInService;

        TakeNextHours(today);
        if (NextHoursFrom == next.From && next.Hours.Equals(NextHours))
            return Result.Success;

        // Later than the ones there are, the normal week goes on for longer: it comes back as when these are taken away.
        var goesOn = next.From > NextHoursFrom ? AcceptsTheWeekThatComesBack(now) : Result.Success;
        if (goesOn.IsFailure)
            return goesOn;

        var loaded = (AsTimetable(hasStops) with { Next = next }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        (NextHours, NextHoursFrom) = (next.Hours, next.From);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>The normal week goes on as it is. Once the next hours began they are the normal ones, and stay.</summary>
    /// <param name="isInService">Whether its branch works, so it keeps hours on some day.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="now">The instant.</param>
    public Result UnplanNext(bool isInService, IReadOnlyCollection<Service> offers, DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        TakeNextHours(today);
        if (NextHours is null)
            return Result.Success;

        if (isInService && Hours?.OpensFor(offers) is not true)
            return BranchErrors.RequiredInService;

        var accepted = AcceptsTheWeekThatComesBack(now);
        if (accepted.IsFailure)
            return accepted;

        var loaded = (AsTimetable(hasStops: false) with { Next = null }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        (NextHours, NextHoursFrom) = (null, null);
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

    /// <summary>Says what a day is like, whole.</summary>
    /// <param name="date">The day and its plan.</param>
    /// <param name="loading">What is done with what was said of it before.</param>
    /// <param name="hasStops">Whether it is of a food truck, which a date only closes.</param>
    /// <param name="isInService">Whether its branch works, so others hear of it.</param>
    /// <param name="now">The instant.</param>
    public Result Load(SpecialDate date, Loading loading, bool hasStops, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(date);
        var timetable = AsTimetable(hasStops);
        var today = timetable.DayOf(now);
        if (date.Day < today)
            return TimetableErrors.DatePassed;

        if (date.Day > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var before = _dates.Find(one => one.Day == date.Day);
        if (before is not null && loading is Loading.LeavesWhatThereIs)
            return TimetableErrors.AlreadyLoaded;

        if (date.Equals(before))
            return Result.Success;

        if (before is null && _dates.Count(one => one.Day >= today) >= MaxDates)
            return TimetableErrors.TooManyDates;

        var accepted = timetable.Accepts(date);
        if (accepted.IsFailure)
            return accepted;

        _dates.RemoveAll(one => one.Day == date.Day || one.Day < today.AddDays(-DaysOfWhatPassed));

        // The same date is loaded for several branches, and each keeps its own.
        _dates.Add(date with { });
        EndOpeningsWithNoStop(hasStops, now);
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
    /// What it does on a holiday, in place of what the day had. "As usual" follows the hours of that day, so it leaves nothing loaded.
    /// </summary>
    /// <param name="holiday">The holiday.</param>
    /// <param name="plan">What is open on it; none for "as usual".</param>
    /// <param name="loading">What is done with a day that somebody loaded by hand, or for another holiday.</param>
    /// <param name="hasStops">Whether it is of a food truck, which a holiday only closes.</param>
    /// <param name="isInService">Whether its branch works, so others hear of it.</param>
    /// <param name="now">The instant.</param>
    public Result Answer(
        Holiday holiday,
        DayPlan? plan,
        Loading loading,
        bool hasStops,
        bool isInService,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(holiday);
        if (holiday.Day < AsTimetable(hasStops).DayOf(now))
            return TimetableErrors.DatePassed;

        // What somebody loaded by hand, or for another holiday of that day, is not lost without being told.
        var isOfAnother = _dates.Exists(date => date.Day == holiday.Day && date.Answers != holiday.Name);
        if (isOfAnother && loading is Loading.LeavesWhatThereIs)
            return TimetableErrors.AlreadyLoaded;

        if (plan is null)
            return Unload(holiday.Day, isInService, now);

        SpecialDate date = new(holiday.Day, plan) { Calendar = holiday.Calendar, HolidayKey = holiday.Key };
        return Load(date, Loading.Replaces, hasStops, isInService, now);
    }

    /// <summary>
    /// Whether the day is still as an answer left it. The last thing that somebody did counts: one whose day was loaded or deleted by
    /// hand is no answer any more.
    /// </summary>
    public bool Stands(Holiday holiday, HolidayAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        var loaded = _dates.Find(date => date.Day == holiday.Day);
        return answer is HolidayAnswer.AsUsual ? loaded is null : loaded?.Answers == holiday.Name;
    }

    /// <summary>What does not come back when its branch goes on the road.</summary>
    public LostHours LostOnTheRoad(DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        var (hours, next) = HoursOn(today);
        return new(
            hours is not null,
            next is not null,
            _dates.Count(date => date.Day >= today && !date.Plan.IsClosed),
            _periods.Count(period => period.Hours is not null && !(period.LastDay < today))
        );
    }

    /// <summary>
    /// That holiday is not that day any more, or not in the city of the branch. What was loaded for it stays, and is marked for somebody to look at. It says whether
    /// there was anything to mark.
    /// </summary>
    public bool LookAgainAt(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        var index = _dates.FindIndex(date =>
            date.Day == holiday.Day && date.Answers == holiday.Name && !date.NeedsReview
        );
        if (index < 0)
            return false;

        _dates[index] = _dates[index] with { NeedsReview = true };
        return true;
    }

    /// <summary>That holiday is that day after all, so nobody has to look at what was loaded for it.</summary>
    public void IsKeptAfterAll(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        var index = _dates.FindIndex(date =>
            date.Day == holiday.Day && date.Answers == holiday.Name && date.NeedsReview
        );
        if (index >= 0)
            _dates[index] = _dates[index] with { NeedsReview = false };
    }

    /// <summary>
    /// Says what some days in a row are like, whole, in place of the period with its id. Two never hold the same day: what another
    /// one has on those days is refused, or gives way when this one replaces it.
    /// </summary>
    /// <param name="period">The days and their hours.</param>
    /// <param name="loading">What is done with the other periods of those days.</param>
    /// <param name="hasStops">Whether it is of a food truck, which a period only closes.</param>
    /// <param name="isInService">Whether its branch works, so others hear of it.</param>
    /// <param name="now">The instant.</param>
    public Result Load(Period period, Loading loading, bool hasStops, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(period);
        var timetable = AsTimetable(hasStops);
        var today = timetable.DayOf(now);
        var before = _periods.Find(one => one.Id == period.Id);

        // One that began is said with the first day it had, and changes from today on.
        var isKept = period.FirstDay == before?.FirstDay;
        if (
            period.LastDay < today
            || before?.LastDay < today
            || (!isKept && (period.FirstDay < today || before?.FirstDay < today))
        )
            return TimetableErrors.PeriodPassed;

        var furthest = today.AddMonths(Branch.MonthsAhead);
        if (period.FirstDay > furthest || period.LastDay > furthest)
            return TimetableErrors.DateTooFar;

        var others = _periods.Where(one => one.Id != period.Id).ToList();
        if (loading is Loading.LeavesWhatThereIs && others.Exists(one => one.Overlaps(period.Days)))
            return TimetableErrors.PeriodOverlaps;

        if (period.Equals(before) && !others.Exists(one => one.Overlaps(period.Days)))
            return Result.Success;

        // What it was on the days that passed stays as it was.
        IReadOnlyList<Period> pieces = before?.Becoming(period, today) ?? [period with { }];
        var accepted = timetable.Accepts(pieces[^1]);
        if (accepted.IsFailure)
            return accepted;

        List<Period> left = [.. others.SelectMany(one => one.Without(period.Days)), .. pieces];
        if (left.Count(one => !(one.LastDay < today)) > MaxPeriods)
            return TimetableErrors.TooManyPeriods;

        _periods.Clear();
        _periods.AddRange(
            left.Where(one => !(one.LastDay < today.AddDays(-DaysOfWhatPassed))).OrderBy(one => one.FirstDay)
        );
        EndOpeningsWithNoStop(hasStops, now);
        Tell(isInService, now);
        if (period.LastDay is null && before is not { LastDay: null })
            Raise(new ScheduleClosedWithoutEnd(Id, now));

        return Result.Success;
    }

    /// <summary>
    /// Those days are as any others again. One that began ends yesterday: the days that passed stay as they were.
    /// </summary>
    public Result Unload(PeriodId id, bool isInService, DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        var index = _periods.FindIndex(period => period.Id == id);
        if (index < 0)
            return Result.Success;

        if (_periods[index].LastDay < today)
            return TimetableErrors.PeriodPassed;

        var left = _periods[index].Without(new(today, Last: null)).ToList();
        _periods.RemoveAt(index);
        _periods.InsertRange(index, left);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>Whether something is loaded for a day so far away.</summary>
    public Result Reaches(DateOnly day, DateTimeOffset now) =>
        day > AsTimetable(hasStops: false).DayOf(now).AddMonths(Branch.MonthsAhead)
            ? TimetableErrors.DateTooFar
            : Result.Success;

    /// <summary>
    /// Loads a stop, or says whole what one with its id is now. Two are never at the same time of a day. One that began is said with the
    /// first day it had, and changes from today on, or from tomorrow when its new hours of today passed. The days that somebody cancelled
    /// stay so while it still goes on them.
    /// </summary>
    /// <param name="stop">The stop.</param>
    /// <param name="hasStops">Whether it is of a food truck.</param>
    /// <param name="isInService">Whether its branch works, so others hear of it.</param>
    /// <param name="now">The instant.</param>
    public Result Load(Stop stop, bool hasStops, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (!hasStops)
            return StopErrors.NotAFoodTruck;

        var timetable = AsTimetable(hasStops);
        var today = timetable.DayOf(now);
        var before = _stops.Find(one => one.Id == stop.Id);

        if (before is not null && OnlyHides(stop, before, isInService, now))
            return Result.Success;

        var tonight = LeftForTonight(stop, timetable, now);
        if (stop.IsPublic && (before is { IsPublic: false } || tonight is { IsPublic: false }))
            return StopErrors.ShownApart;

        var isKept = stop.FirstDay == before?.FirstDay;
        if (
            stop.LastDay < today
            || before?.LastDay < today
            || (!isKept && (stop.FirstDay < today || before?.FirstDay < today))
        )
            return StopErrors.Passed;

        var furthest = today.AddMonths(Branch.MonthsAhead);
        if (stop.FirstDay > furthest || stop.LastDay > furthest)
            return TimetableErrors.DateTooFar;

        // Only once it is of a day that somebody may load: the calendar has no day before its first one.
        var accepted = timetable.Accepts(stop);
        if (accepted.IsFailure)
            return accepted;

        var loaded = before is null ? stop : stop.Keeping(before);
        if (loaded.Equals(before))
            return Result.Success;

        var changed = timetable.Change(tonight ?? before, loaded, now);
        if (changed.IsFailure)
            return changed.Error;

        Stop[] others = [.. _stops.Where(one => one.Id != stop.Id && one.Id != tonight?.Id)];
        (var passed, loaded) = changed.Value;
        loaded = AfterToday(before is null ? loaded : loaded.Keeping(before), before, others, timetable, now);
        if (others.Any(one => loaded.Meets(one, today)))
            return StopErrors.Overlaps;

        if (!HasRoomFor(stop, others, timetable, now))
            return StopErrors.TooMany;

        Replace(before, loaded, today);
        Replace(tonight, passed, today);
        if (!loaded.IsPublic)
            HideWhereItWas(loaded, before, now);

        EndOpeningsWithNoStop(hasStops, now);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>
    /// Nobody else sees the place of a stop any more, nor where it was. It may be a home, so nothing refuses it: one that was deleted is hidden
    /// where it is still written.
    /// </summary>
    /// <param name="id">The stop.</param>
    /// <param name="isHeardOf">Whether others heard of its branch, so they hear this too.</param>
    /// <param name="now">The instant.</param>
    public Result HideStop(StopId id, bool isHeardOf, DateTimeOffset now)
    {
        if ((_stops.Find(stop => stop.Id == id) ?? _stops.Find(stop => stop.PartOf == id)) is not { } stop)
            return StopErrors.NotFound;

        if (HideWhereItWas(stop.Hidden(), stop, now))
            Tell(isHeardOf, now);

        return Result.Success;
    }

    /// <summary>Others see the place of a stop that was hidden, from now on. What is written apart of before, or of tonight, stays hidden.</summary>
    public Result PublishStop(StopId id, bool isInService, DateTimeOffset now)
    {
        if (_stops.Find(stop => stop.Id == id) is not { } stop)
            return StopErrors.NotFound;

        if (stop.IsPublic)
            return Result.Success;

        if (AsTimetable(hasStops: true).IsDone(stop, now))
            return StopErrors.Passed;

        _stops[_stops.IndexOf(stop)] = stop.Shown();
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>
    /// It goes there no more. The days that it was there stay written, today too once it left.
    /// </summary>
    public Result Unload(StopId id, bool isInService, DateTimeOffset now)
    {
        var timetable = AsTimetable(hasStops: true);
        if (_stops.Find(stop => stop.Id == id) is not { } stop)
            return Result.Success;

        var passed = timetable.PassedOf(stop, now);
        if (passed is not null && passed.LastDay == stop.LastDay)
            return StopErrors.Passed;

        Replace(stop, passed, timetable.DayOf(now));
        EndOpeningsWithNoStop(hasStops: true, now);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>It does not go one day of a weekly stop, or goes again. Another one may have been loaded there meanwhile.</summary>
    public Result Cancel(StopId id, DateOnly day, bool isCancelled, bool isInService, DateTimeOffset now)
    {
        if (_stops.Find(stop => stop.Id == id) is not { } stop)
            return StopErrors.NotFound;

        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        if (stop.Weekday is null || day < today || !stop.WouldGoOn(day))
            return StopErrors.NotOnThatDay;

        if (day == today && timetable.HasLeft(stop, now))
            return StopErrors.Passed;

        if (day > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var changed = stop.Cancelling(day, isCancelled);
        if (changed.Equals(stop))
            return Result.Success;

        if (!isCancelled && _stops.Exists(one => one.Id != id && one.IsOn(day) && changed.Meets(one, day)))
            return StopErrors.Overlaps;

        Replace(stop, changed, today);
        EndOpeningsWithNoStop(hasStops: true, now);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>
    /// Its branch becomes a food truck, and goes to its first stop: it has no hours any more, and only what closes it stays of its
    /// dates and its periods.
    /// </summary>
    public Result GoTo(Stop first, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(first);
        (Hours, NextHours, NextHoursFrom) = (null, null, null);
        _dates.RemoveAll(date => !date.Plan.IsClosed);
        _periods.RemoveAll(period => period.Hours is not null);
        EndWhere(change => change.IsOpen, now);
        return Load(first, hasStops: true, isInService, now);
    }

    /// <summary>
    /// Its branch stops being a food truck, and opens at these hours: it goes nowhere any more. Where it was stays written.
    /// </summary>
    /// <param name="hours">The normal week.</param>
    /// <param name="zone">The one of its city.</param>
    /// <param name="hasWorked">Whether it worked before: the days it did keep the zone they had.</param>
    /// <param name="isInService">Whether it works, so it keeps hours on some day and others hear of it.</param>
    /// <param name="offers">The ways it serves.</param>
    /// <param name="now">The instant.</param>
    public Result StayAt(
        Hours hours,
        LocalZone zone,
        bool hasWorked,
        bool isInService,
        IReadOnlyCollection<Service> offers,
        DateTimeOffset now
    )
    {
        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        Stop[] passed = [.. _stops.Select(stop => timetable.PassedOf(stop, now)).OfType<Stop>()];
        _stops.Clear();
        _stops.AddRange(passed);
        EndWhere(change => change.IsOpen, now);
        if (!hasWorked)
            StartIn(zone);
        else if (Zone != zone)
            Follow(today.AddDays(1), zone, LastRule.EndsAt);

        return Plan(hours, hasStops: false, isInService, offers, now);
    }

    /// <summary>
    /// Pauses the branch, or one way it serves, or opens it outside its hours. It ends by itself with the day of work at the
    /// latest, and takes the place of the one of the same scope that was in force. A pause only stops what was opened, which goes on
    /// after it if it had time left.
    /// </summary>
    /// <param name="change">What is changed, since now.</param>
    /// <param name="hasStops">Whether it is of a food truck, which is never open without a place.</param>
    /// <param name="now">The instant.</param>
    /// <returns>The change as it was kept.</returns>
    public Result<LiveChange> Change(LiveChange change, bool hasStops, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        var timetable = AsTimetable(hasStops);
        if (change.Until <= now)
            return TimetableErrors.LiveEndPassed;

        if (change.Until > timetable.BoundsOf(timetable.DayOf(now)).End)
            return TimetableErrors.LiveTooLate;

        // The last thing that was done wins, and the clock of another server may be a little ahead: it begins after all there is.
        if (_live.Count > 0 && _live.Max(before => before.From) is var last && last >= change.From)
            change = change with { From = last.AddMicroseconds(1) };

        // The one it takes the place of is no place to be at any more.
        var left = Ended(_live, IsReplaced, now);
        if (hasStops && change.IsOpen && !MakesAStopLonger(change, left))
            return StopErrors.NeedsAPlace;

        EndWhere(IsReplaced, now);
        _live.RemoveAll(before => before.End < now.AddDays(-DaysOfAnEndedChange));
        _live.Add(change);
        if (!change.IsOpen)
            Raise(new SchedulePaused(Id, LiveScopes.ScopeOf(change.Service), now));

        Raise(new ScheduleLiveChanged(Id, now, FactsAt(change.From)));
        return change;

        bool IsReplaced(LiveChange before) => before.Service == change.Service && (change.IsOpen || !before.IsOpen);
    }

    /// <summary>Ends a pause, or an extra opening, before its time. One that is over already stays as it was.</summary>
    /// <param name="id">What ends.</param>
    /// <param name="isOpen">Whether it is an opening.</param>
    /// <param name="hasStops">Whether it is of a food truck, whose other openings may have been there only by this one.</param>
    /// <param name="now">The instant.</param>
    public Result End(LiveChangeId id, bool isOpen, bool hasStops, DateTimeOffset now)
    {
        if (!_live.Exists(change => change.Id == id && change.IsOpen == isOpen))
            return TimetableErrors.LiveNotFound;

        if (EndWhere(change => change.Id == id, now))
        {
            EndOpeningsWithNoStop(hasStops, now);
            Raise(new ScheduleLiveChanged(Id, now, FactsAt(now)));
        }

        return Result.Success;
    }

    /// <summary>Its branch is closed for good: nothing that was changed at the moment waits for it to come back.</summary>
    public void EndAll(bool isInService, DateTimeOffset now)
    {
        if (EndWhere(_ => true, now) && isInService)
            Raise(new ScheduleLiveChanged(Id, now, FactsAt(now)));
    }

    /// <summary>Its branch begins to work: other modules hear when it is open, with what they hear of the branch.</summary>
    public void Launch(DateTimeOffset now) => Tell(isInService: true, now);

    /// <summary>
    /// Whether another of its kind may be loaded. The weekly ones that end today are counted apart: one of them may be what is left for tonight
    /// of one that goes on.
    /// </summary>
    private static bool HasRoomFor(Stop stop, Stop[] others, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var alike = others.Count(one =>
            (one.Weekday is null) == (stop.Weekday is null)
            && (one.LastDay <= today) == (stop.LastDay <= today)
            && !timetable.IsDone(one, now)
        );
        return alike < (stop.Weekday is null ? MaxSingleStops : MaxWeeklyStops);
    }

    /// <summary>
    /// It was today already and those hours are over, so that is written, and the same stop goes on from tomorrow: it is no other one that it
    /// would meet. It is not taken away from where the truck is now, on a second visit of the day.
    /// </summary>
    private static Stop AfterToday(Stop loaded, Stop? before, Stop[] others, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var isThereAgain = before?.IsOn(today) is true && !timetable.HasLeft(loaded, now);
        return !isThereAgain && others.Any(one => one.Root == loaded.Root && loaded.Meets(one, today))
            ? loaded.StartingOn(today.AddDays(1)) ?? loaded
            : loaded;
    }

    /// <summary>The same changes, with the ones of these that go on ended now.</summary>
    private static List<LiveChange> Ended(
        IEnumerable<LiveChange> live,
        Predicate<LiveChange> isIt,
        DateTimeOffset now
    ) =>
        [
            .. live.Select(change =>
                change.End <= now || change.End <= change.From || !isIt(change)
                    ? change
                    : change with
                    {
                        EndedAt = change.From > now ? change.From : now,
                    }
            ),
        ];

    /// <summary>
    /// When the day began to end at another hour with the next hours, or after them, nobody looked at a week that was going to be over by then.
    /// Any other was looked at since, or loaded for that end already. The rest was looked at when it was loaded, and does not come back with it.
    /// </summary>
    private Result AcceptsTheWeekThatComesBack(DateTimeOffset now)
    {
        var usual = AsTimetable(hasStops: false) with
        {
            Next = null,
            Dates = new Dictionary<DateOnly, SpecialDate>(),
            Periods = [],
            Stops = [],
        };
        if (NextHoursFrom <= LastRule.From)
            return (usual with { Rules = [usual.RuleOf(usual.DayOf(now))] }).Accepts(LastRule);

        return Hours is null ? Result.Success : usual.Accepts(Hours);
    }

    /// <summary>Once their day came, the next hours are the normal ones.</summary>
    private void TakeNextHours(DateOnly today)
    {
        var (hours, next) = HoursOn(today);
        (Hours, NextHours, NextHoursFrom) = (hours, next?.Hours, next?.From);
    }

    /// <summary>A food truck is never open without a place, so an opening that touches no stop would open nothing.</summary>
    private bool MakesAStopLonger(LiveChange opening, IEnumerable<LiveChange> left)
    {
        var timetable = AsTimetable(hasStops: true) with { Live = [.. left, opening] };
        var today = OpenDay.Of(timetable, timetable.DayOf(opening.From), opening.Service);
        return today.At(opening.From) is (true, OpeningLayer.Live);
    }

    /// <summary>
    /// What is left for tonight of a stop that was moved to another day while the truck was there, when it is said to be today again: it gives
    /// way, as the stop would if nobody had moved it. None when it is not today, or those hours are over.
    /// </summary>
    private Stop? LeftForTonight(Stop said, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        return said.IsOn(today)
            ? _stops.Find(one => one.PartOf == said.Id && one.IsOn(today) && !timetable.HasLeft(one, now))
            : null;
    }

    /// <summary>
    /// The openings of a food truck that make no stop longer any more, since the stop is gone or its day is closed: they open nothing, so
    /// they end, and nobody is told that they go on.
    /// </summary>
    private void EndOpeningsWithNoStop(bool hasStops, DateTimeOffset now)
    {
        if (!hasStops)
            return;

        // What pauses them says nothing of where the truck is.
        var timetable = AsTimetable(hasStops) with { Live = [.. _live.Where(change => change.IsOpen)] };
        var today = timetable.DayOf(now);
        EndWhere(change => change.IsOpen && !IsAtAStop(change), now);

        bool IsAtAStop(LiveChange opening) =>
            OpenDay.Of(timetable, today, opening.Service).At(opening.From > now ? opening.From : now)
                is (true, OpeningLayer.Live);
    }

    /// <summary>Whoever finds out that it was a home hides it, also once it is over. It says whether that is all there was to do.</summary>
    private bool OnlyHides(Stop said, Stop before, bool isInService, DateTimeOffset now)
    {
        var hidden = before.Hidden();
        if (before.LastDay < AsTimetable(hasStops: true).DayOf(now) || said.Keeping(before) != hidden)
            return false;

        if (HideWhereItWas(hidden, before, now))
            Tell(isInService, now);

        return true;
    }

    /// <summary>
    /// What is written of the same stop goes with it, wherever it was: it may be a home, and it was one then too. So does another stop that
    /// ended there, or ends today. It says whether there was any left to hide.
    /// </summary>
    private bool HideWhereItWas(Stop hidden, Stop? before, DateTimeOffset now)
    {
        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        var isNews = false;
        for (var index = 0; index < _stops.Count; index++)
        {
            var stop = _stops[index];
            var isOver = timetable.IsDone(stop, now) || (stop.Weekday is not null && stop.LastDay <= today);
            var isThere = stop.Place == hidden.Place || stop.Place == before?.Place;
            if (!stop.IsPublic || (stop.Root != hidden.Root && !(isThere && isOver)))
                continue;

            _stops[index] = stop.Hidden();
            isNews = true;
        }

        return isNews;
    }

    private void Replace(Stop? before, Stop? after, DateOnly today)
    {
        _stops.RemoveAll(stop => stop.Id == before?.Id || stop.LastDay < today.AddDays(-DaysOfWhatPassed));
        if (after is not null)
            _stops.Add(after);
    }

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

    /// <summary>
    /// Ends the ones of these that go on. It says whether there was any. One that somebody began while this one waited for its turn
    /// may begin after now: it ends where it begins.
    /// </summary>
    private bool EndWhere(Predicate<LiveChange> isIt, DateTimeOffset now)
    {
        var after = Ended(_live, isIt, now);
        if (after.SequenceEqual(_live))
            return false;

        for (var index = 0; index < after.Count; index++)
            _live[index] = after[index];

        return true;
    }
}
