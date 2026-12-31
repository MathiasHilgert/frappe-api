using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// Everything about the time of a branch, whose id it has. It is apart from what the branch says of itself, with a
/// version of its own, so whoever changes the hours of a Saturday never stops whoever writes the description.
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
    /// How long a date, a period and a stop that passed are kept. Nothing asks for them later, and the audit says what
    /// there was.
    /// </summary>
    public const int DaysOfWhatPassed = 60;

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

    /// <summary>
    /// The end of the day that the normal week was looked at with. It is not the last one when the day began to end at
    /// another hour while the next hours were ahead: nobody looked at a week that was going to be over.
    /// </summary>
    [NotAudited("Nobody says it: it follows from the week and the end of the day, which are.")]
    public TimeOnly? HoursLookedAtWith { get; private set; }

    /// <summary>The normal week from a day to come on. None when nothing changes.</summary>
    [Auditable]
    public Hours? NextHours { get; private set; }

    /// <summary>The first day the next hours count for.</summary>
    public DateOnly? NextHoursFrom { get; private set; }

    /// <summary>The one of its city, from the last rule on.</summary>
    public LocalZone Zone => LastRule.Zone;

    private DayRule LastRule => _rules.MaxBy(rule => rule.From)!;

    private Itinerary Itinerary => new(_stops);

    private LiveLog LiveLog => new(_live);

    /// <summary>
    /// The one of a new branch: no hours yet, in the zone of its city and with the usual end of the day.
    /// </summary>
    public static Schedule Of(BranchId branch, LocalZone zone, DateTimeOffset now)
    {
        var schedule = new Schedule(branch);

        // Before the end of the day it is still the day of work of yesterday.
        var today = DateOnly.FromDateTime(zone.ClockAt(now).Add(-DayRule.UsualEnd.ToTimeSpan()));
        schedule._rules.Add(new(today, zone, DayRule.UsualEnd));
        return schedule;
    }

    /// <summary>
    /// The one of a new branch that is like another one: its normal week, the one that is about to count and when its
    /// day ends, in the zone of the new city. Its dates, its periods and what was paused are of that other one.
    /// </summary>
    public static Schedule Like(Schedule other, BranchId branch, LocalZone zone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(other);
        var schedule = new Schedule(branch);

        // They are in the same day of work: the one before may have ended at another hour, and the next one may too.
        var timetable = other.AsTimetable(hasStops: false);
        var today = timetable.DayOf(now);
        var yesterday = timetable.RuleOf(today.AddDays(-1));
        if (yesterday.EndsAt != timetable.RuleOf(today).EndsAt)
            schedule.Follow(today.AddDays(-1), zone, yesterday.EndsAt);

        schedule.Follow(today, zone, timetable.RuleOf(today).EndsAt);
        schedule.Follow(other.LastRule.From > today ? other.LastRule.From : today, zone, other.LastRule.EndsAt);
        (schedule.Hours, schedule.HoursLookedAtWith) = (other.Hours, other.HoursLookedAtWith);
        (schedule.NextHours, schedule.NextHoursFrom) = (other.NextHours, other.NextHoursFrom);
        schedule.TakeNextHours(schedule.AsTimetable(hasStops: false).DayOf(now));
        return schedule;
    }

    /// <summary>
    /// The city of a branch that never worked is in this zone: there is no day of work behind to respect.
    /// </summary>
    public void StartIn(LocalZone zone)
    {
        if (Zone == zone)
            return;

        DayRule[] rules = [.. _rules.Select(rule => rule with { Zone = zone })];
        _rules.Clear();
        _rules.AddRange(rules);
    }

    /// <summary>
    /// Another zone from the next day of work on: the one of today ends at the hour it had, and what was sold until
    /// then is of the days it was of.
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
    /// The normal week of a day of work, and the one that is still ahead of it: once their day came the next hours are
    /// the normal ones, though nobody touched them.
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
        return new(
            [.. _rules.OrderBy(rule => rule.From)],
            hours,
            next,
            [.. _periods.Where(period => !(period.LastDay < today)).OrderBy(period => period.FirstDay)],
            StopsFrom(today),
            [.. _dates.Where(date => date.Day >= today).OrderBy(date => date.Day)],
            LiveLog.InForceAt(now)
        );
    }

    /// <summary>
    /// Whether it opens on some day for one of these ways of serving, which a branch needs to be in service: with the
    /// hours of a day of work, and with the ones that are still ahead of it.
    /// </summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers, DateOnly today)
    {
        var (hours, next) = HoursOn(today);
        return (hours ?? next?.Hours)?.OpensFor(offers) is true && (next?.Hours ?? hours)!.OpensFor(offers);
    }

    /// <summary>
    /// The stops that a food truck still goes to, which it needs to be in service. One of today that is over is not one
    /// of them.
    /// </summary>
    public IReadOnlyList<Stop> StopsAhead(DateTimeOffset now) => Itinerary.Ahead(AsTimetable(hasStops: true), now);

    /// <summary>
    /// The stops of a day of work or later, the next one first. A branch with hours of its own goes nowhere, though the
    /// stops of when it was a food truck stay written.
    /// </summary>
    public IReadOnlyList<Stop> StopsFrom(DateOnly today) => HoursOn(today) is (null, null) ? Itinerary.From(today) : [];

    /// <summary>
    /// The same, with the ones that go nowhere because somebody cancelled each of their days: they may come back, they
    /// count for the maximum, and only whoever sees them can take them away.
    /// </summary>
    public IReadOnlyList<Stop> StopsToLoad(DateTimeOffset now)
    {
        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        return HoursOn(today) is (null, null) ? [.. Itinerary.From(today), .. Itinerary.Cancelled(timetable, now)] : [];
    }

    /// <summary>The normal week from now on, whole.</summary>
    /// <param name="hours">The week.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="now">The instant.</param>
    public Result Plan(Hours hours, ScheduledBranch branch, IReadOnlyCollection<Service> offers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(hours);
        var accepted = AsTimetable(branch.HasStops).Accepts(hours);
        if (accepted.IsFailure)
            return accepted;

        if (branch.IsInService && !hours.OpensFor(offers))
            return BranchErrors.RequiredInService;

        var today = AsTimetable(branch.HasStops).DayOf(now);
        TakeNextHours(today);
        if (hours.Equals(Hours))
        {
            HoursLookedAtWith = LastRule.EndsAt;
            return Result.Success;
        }

        var loaded = (AsTimetable(branch.HasStops) with { Hours = hours }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        (Hours, HoursLookedAtWith) = (hours, LastRule.EndsAt);
        Tell(branch.IsInService, now);
        return Result.Success;
    }

    /// <summary>
    /// The normal week from a day to come on. There is one at a time: these take the place of the ones there were.
    /// </summary>
    /// <param name="next">The week, and its first day.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="offers">The ways its branch serves.</param>
    /// <param name="now">The instant.</param>
    public Result PlanNext(
        NextHours next,
        ScheduledBranch branch,
        IReadOnlyCollection<Service> offers,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(next);
        var timetable = AsTimetable(branch.HasStops);
        var today = timetable.DayOf(now);
        if (next.From <= today)
            return TimetableErrors.NextHoursNotAhead;

        if (next.From > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var accepted = timetable.Accepts(next.Hours);
        if (accepted.IsFailure)
            return accepted;

        if (branch.IsInService && !next.Hours.OpensFor(offers))
            return BranchErrors.RequiredInService;

        TakeNextHours(today);
        if (NextHoursFrom == next.From && next.Hours.Equals(NextHours))
            return Result.Success;

        // Later than the ones there are, the normal week goes on for longer: it comes back as when these are taken
        // away.
        var goesOn = next.From > NextHoursFrom ? AcceptsTheWeekThatComesBack() : Result.Success;
        if (goesOn.IsFailure)
            return goesOn;

        var loaded = (AsTimetable(branch.HasStops) with { Next = next }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        (NextHours, NextHoursFrom) = (next.Hours, next.From);
        Tell(branch.IsInService, now);
        return Result.Success;
    }

    /// <summary>
    /// The normal week goes on as it is. Once the next hours began they are the normal ones, and stay.
    /// </summary>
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

        var accepted = AcceptsTheWeekThatComesBack();
        if (accepted.IsFailure)
            return accepted;

        var loaded = (AsTimetable(hasStops: false) with { Next = null }).StillSaysEveryService(today);
        if (loaded.IsFailure)
            return loaded;

        (NextHours, NextHoursFrom) = (null, null);
        Tell(isInService, now);
        return Result.Success;
    }

    /// <summary>
    /// The hour its day of work ends, from the next one on: what is sold tonight is of the day it was going to be of.
    /// </summary>
    public Result EndDayAt(TimeOnly end, ScheduledBranch branch, DateTimeOffset now)
    {
        if (end > DayRule.LatestEnd)
            return TimetableErrors.DayEndTooLate;

        if (end == LastRule.EndsAt)
            return Result.Success;

        var timetable = AsTimetable(branch.HasStops);
        DayRule rule = new(timetable.DayOf(now).AddDays(1), Zone, end);
        var accepted = timetable.Accepts(rule);
        if (accepted.IsFailure)
            return accepted;

        Follow(rule.From, rule.Zone, rule.EndsAt);
        if (NextHours is null)
            HoursLookedAtWith = rule.EndsAt;

        Tell(branch.IsInService, now);
        return Result.Success;
    }

    /// <summary>Says what a day is like, whole.</summary>
    /// <param name="date">The day and its plan.</param>
    /// <param name="loading">What is done with what was said of it before.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="now">The instant.</param>
    public Result Load(SpecialDate date, Loading loading, ScheduledBranch branch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(date);
        var timetable = AsTimetable(branch.HasStops);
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
        LiveLog.EndOpeningsWithNoStop(AsTimetable(branch.HasStops), now);
        Tell(branch.IsInService, now);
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
    /// What it does on a holiday, in place of what the day had. "As usual" follows the hours of that day, so it leaves
    /// nothing loaded.
    /// </summary>
    /// <param name="holiday">The holiday.</param>
    /// <param name="plan">What is open on it; none for "as usual".</param>
    /// <param name="loading">What is done with a day that somebody loaded by hand, or for another holiday.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="now">The instant.</param>
    public Result Answer(Holiday holiday, DayPlan? plan, Loading loading, ScheduledBranch branch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        if (holiday.Day < AsTimetable(branch.HasStops).DayOf(now))
            return TimetableErrors.DatePassed;

        // What somebody loaded by hand, or for another holiday of that day, is not lost without being told.
        var isOfAnother = _dates.Exists(date => date.Day == holiday.Day && date.Answers != holiday.Name);
        if (isOfAnother && loading is Loading.LeavesWhatThereIs)
            return TimetableErrors.AlreadyLoaded;

        if (plan is null)
            return Unload(holiday.Day, branch.IsInService, now);

        SpecialDate date = new(holiday.Day, plan) { Calendar = holiday.Calendar, HolidayKey = holiday.Key };
        return Load(date, Loading.Replaces, branch, now);
    }

    /// <summary>
    /// Whether the day is still as an answer left it. The last thing that somebody did counts: one whose day was loaded
    /// or deleted by hand is no answer any more.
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
    /// That holiday is not that day any more, or not in the city of the branch. What was loaded for it stays, and is
    /// marked for somebody to look at. It says whether there was anything to mark.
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
    /// Says what some days in a row are like, whole, in place of the period with its id. Two never hold the same day:
    /// what another one has on those days is refused, or gives way when this one replaces it.
    /// </summary>
    /// <param name="period">The days and their hours.</param>
    /// <param name="loading">What is done with the other periods of those days.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="now">The instant.</param>
    public Result Load(Period period, Loading loading, ScheduledBranch branch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(period);
        var timetable = AsTimetable(branch.HasStops);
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
        LiveLog.EndOpeningsWithNoStop(AsTimetable(branch.HasStops), now);
        Tell(branch.IsInService, now);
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
    /// Loads a stop, or says whole what one with its id is now. Two are never at the same time of a day. One that began
    /// is said with the first day it had, and changes from today on, or from tomorrow when its new hours of today
    /// passed. The days that somebody cancelled stay so while it still goes on them.
    /// </summary>
    /// <param name="stop">The stop.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="now">The instant.</param>
    public Result Load(Stop stop, ScheduledBranch branch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        return branch.HasStops
            ? TellTheStops(Itinerary.Load(stop, AsTimetable(hasStops: true), now), branch.IsInService, now)
            : StopErrors.NotAFoodTruck;
    }

    /// <summary>
    /// Nobody else sees the place of a stop any more, nor where it was. It may be a home, so nothing refuses it: one
    /// that was deleted is hidden where it is still written.
    /// </summary>
    /// <param name="id">The stop.</param>
    /// <param name="isHeardOf">Whether others heard of its branch, so they hear this too.</param>
    /// <param name="now">The instant.</param>
    public Result HideStop(StopId id, bool isHeardOf, DateTimeOffset now) =>
        TellTheStops(Itinerary.Hide(id, AsTimetable(hasStops: true), now), isHeardOf, now);

    /// <summary>
    /// Others see the place of a stop that was hidden, from now on. What is written apart of before, or of tonight,
    /// stays hidden.
    /// </summary>
    public Result PublishStop(StopId id, bool isInService, DateTimeOffset now) =>
        TellTheStops(Itinerary.Publish(id, AsTimetable(hasStops: true), now), isInService, now);

    /// <summary>
    /// It goes there no more. The days that it was there stay written, today too once it left.
    /// </summary>
    public Result Unload(StopId id, bool isInService, DateTimeOffset now) =>
        TellTheStops(Itinerary.Unload(id, AsTimetable(hasStops: true), now), isInService, now);

    /// <summary>
    /// It does not go one day of a weekly stop, or goes again. Another one may have been loaded there meanwhile.
    /// </summary>
    public Result Cancel(StopId id, DateOnly day, bool isCancelled, ScheduledBranch branch, DateTimeOffset now) =>
        TellTheStops(Itinerary.Cancel(id, day, isCancelled, AsTimetable(hasStops: true), now), branch.IsInService, now);

    /// <summary>
    /// Its branch becomes a food truck, and goes to its first stop: it has no hours any more, and only what closes it
    /// stays of its dates and its periods.
    /// </summary>
    public Result GoTo(Stop first, bool isInService, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(first);
        (Hours, NextHours, NextHoursFrom) = (null, null, null);
        _dates.RemoveAll(date => !date.Plan.IsClosed);
        _periods.RemoveAll(period => period.Hours is not null);
        LiveLog.EndWhere(change => change.IsOpen, now);
        return Load(first, new ScheduledBranch { HasStops = true, IsInService = isInService }, now);
    }

    /// <summary>
    /// Its branch stops being a food truck, and opens at these hours: it goes nowhere any more. Where it was stays
    /// written.
    /// </summary>
    /// <param name="hours">The normal week.</param>
    /// <param name="zone">The one of its city.</param>
    /// <param name="hasWorked">Whether it worked before: the days it did keep the zone they had.</param>
    /// <param name="branch">What it is from now on.</param>
    /// <param name="offers">The ways it serves.</param>
    /// <param name="now">The instant.</param>
    public Result StayAt(
        Hours hours,
        LocalZone zone,
        bool hasWorked,
        ScheduledBranch branch,
        IReadOnlyCollection<Service> offers,
        DateTimeOffset now
    )
    {
        var timetable = AsTimetable(hasStops: true);
        var today = timetable.DayOf(now);
        Itinerary.End(timetable, now);
        LiveLog.EndWhere(change => change.IsOpen, now);
        if (!hasWorked)
            StartIn(zone);
        else if (Zone != zone)
            Follow(today.AddDays(1), zone, LastRule.EndsAt);

        return Plan(hours, branch, offers, now);
    }

    /// <summary>
    /// Pauses the branch, or one way it serves, or opens it outside its hours. It ends by itself with the day of work
    /// at the latest, and takes the place of the one of the same scope that was in force. A pause only stops what was
    /// opened, which goes on after it if it had time left.
    /// </summary>
    /// <param name="change">What is changed, since now.</param>
    /// <param name="hasStops">Whether it is of a food truck, which is never open without a place.</param>
    /// <param name="now">The instant.</param>
    /// <returns>The change as it was kept.</returns>
    public Result<LiveChange> Change(LiveChange change, bool hasStops, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        var changed = LiveLog.Change(change, AsTimetable(hasStops), now);
        if (changed.IsFailure)
            return changed;

        var kept = changed.Value;
        if (!kept.IsOpen)
            Raise(new SchedulePaused(Id, LiveScopes.ScopeOf(kept.Service), now));

        Raise(new ScheduleLiveChanged(Id, now, FactsAt(kept.From)));
        return kept;
    }

    /// <summary>Ends a pause, or an extra opening, before its time. One that is over already stays as it was.</summary>
    /// <param name="id">What ends.</param>
    /// <param name="isOpen">Whether it is an opening.</param>
    /// <param name="branch">What its branch is: the other openings of a food truck may have been there only by this
    /// one.</param>
    /// <param name="now">The instant.</param>
    public Result End(LiveChangeId id, bool isOpen, ScheduledBranch branch, DateTimeOffset now)
    {
        if (!_live.Exists(change => change.Id == id && change.IsOpen == isOpen))
            return TimetableErrors.LiveNotFound;

        if (LiveLog.EndWhere(change => change.Id == id, now))
        {
            LiveLog.EndOpeningsWithNoStop(AsTimetable(branch.HasStops), now);
            Raise(new ScheduleLiveChanged(Id, now, FactsAt(now)));
        }

        return Result.Success;
    }

    /// <summary>
    /// Its branch is closed for good: nothing that was changed at the moment waits for it to come back.
    /// </summary>
    public void EndAll(bool isInService, DateTimeOffset now)
    {
        if (LiveLog.EndWhere(_ => true, now) && isInService)
            Raise(new ScheduleLiveChanged(Id, now, FactsAt(now)));
    }

    /// <summary>
    /// Its branch begins to work: other modules hear when it is open, with what they hear of the branch.
    /// </summary>
    public void Launch(DateTimeOffset now) => Tell(isInService: true, now);

    /// <summary>
    /// The normal week goes on for longer than somebody thought, and the day may end at another hour than when it was
    /// looked at: what would be cut then, or be of another day, is named. The rest was looked at when it was loaded,
    /// and does not come back with it.
    /// </summary>
    private Result AcceptsTheWeekThatComesBack()
    {
        if (Hours is null)
            return Result.Success;

        var usual = AsTimetable(hasStops: false) with
        {
            Next = null,
            Dates = new Dictionary<DateOnly, SpecialDate>(),
            Periods = [],
            Stops = [],
        };
        return HoursLookedAtWith is { } before && before != LastRule.EndsAt
            ? (usual with { Rules = [LastRule with { EndsAt = before }] }).Accepts(LastRule)
            : usual.Accepts(Hours);
    }

    /// <summary>Once their day came, the next hours are the normal ones.</summary>
    private void TakeNextHours(DateOnly today)
    {
        if (NextHoursFrom is not { } from || from > today)
            return;

        // They were looked at each time that the end of the day changed.
        (Hours, NextHours, NextHoursFrom, HoursLookedAtWith) = (NextHours, null, null, LastRule.EndsAt);
    }

    /// <summary>
    /// One rule for each day: a second change of the same day takes the place of the first, or undoes it.
    /// </summary>
    private void Follow(DateOnly from, LocalZone zone, TimeOnly endsAt)
    {
        _rules.RemoveAll(rule => rule.From >= from);
        if (_rules.Count == 0 || LastRule.Zone != zone || LastRule.EndsAt != endsAt)
            _rules.Add(new(from, zone, endsAt));
    }

    /// <summary>
    /// What changed of its stops reaches its openings, which may have been there only by one of them, and the others.
    /// </summary>
    private Result TellTheStops(Result<ItineraryChange> changed, bool isHeardOf, DateTimeOffset now)
    {
        if (changed.IsFailure)
            return changed.Error;

        if (changed.Value is ItineraryChange.Route)
            LiveLog.EndOpeningsWithNoStop(AsTimetable(hasStops: true), now);

        if (changed.Value is not ItineraryChange.None)
            Tell(isHeardOf, now);

        return Result.Success;
    }

    private void Tell(bool isInService, DateTimeOffset now)
    {
        if (isInService)
            Raise(new ScheduleChanged(Id, now, FactsAt(now)));
    }
}
