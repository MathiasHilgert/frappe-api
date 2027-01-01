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
    public LocalZone Zone => DayRules.Last.Zone;

    private DayRules DayRules => new(_rules);

    private WeeklyPlanning Week
    {
        get =>
            new(Hours, HoursLookedAtWith, NextHours is { } next && NextHoursFrom is { } from ? new(next, from) : null);
        set =>
            (Hours, HoursLookedAtWith, NextHours, NextHoursFrom) = (
                value.Hours,
                value.LookedAtWith,
                value.Next?.Hours,
                value.Next?.From
            );
    }

    private SpecialDateCalendar DateCalendar => new(_dates);

    private PeriodCalendar PeriodCalendar => new(_periods);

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
            schedule.DayRules.Follow(today.AddDays(-1), zone, yesterday.EndsAt);

        var last = timetable.LastRule;
        schedule.DayRules.Follow(today, zone, timetable.RuleOf(today).EndsAt);
        schedule.DayRules.Follow(last.From > today ? last.From : today, zone, last.EndsAt);
        schedule.Week = other.Week;
        schedule.TakeNextHours(schedule.AsTimetable(hasStops: false).DayOf(now));
        return schedule;
    }

    /// <summary>
    /// The city of a branch that never worked is in this zone: there is no day of work behind to respect.
    /// </summary>
    public void StartIn(LocalZone zone) => DayRules.StartIn(zone);

    /// <summary>
    /// Another zone from the next day of work on: the one of today ends at the hour it had, and what was sold until
    /// then is of the days it was of.
    /// </summary>
    public void MoveTo(LocalZone zone, bool isInService, DateTimeOffset now)
    {
        if (DayRules.MoveTo(zone, AsTimetable(hasStops: false).DayOf(now)))
            Tell(isInService, now);
    }

    /// <summary>Everything that says when it is open.</summary>
    /// <param name="hasStops">Whether it is a food truck, which its type says.</param>
    public Timetable AsTimetable(bool hasStops) =>
        new(hasStops, _rules, Hours, Week.Next, _dates.ToDictionary(date => date.Day), _periods, _stops, _live);

    /// <summary>
    /// The normal week of a day of work, and the one that is still ahead of it: once their day came the next hours are
    /// the normal ones, though nobody touched them.
    /// </summary>
    public (Hours? Hours, NextHours? Next) HoursOn(DateOnly today) => Week.HoursOn(today);

    /// <summary>What other modules hear of it at an instant.</summary>
    public ScheduleFacts FactsAt(DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        var (hours, next) = HoursOn(today);
        return new(
            [.. _rules.OrderBy(rule => rule.From)],
            hours,
            next,
            PeriodCalendar.From(today),
            StopsFrom(today),
            DateCalendar.From(today),
            LiveLog.InForceAt(now)
        );
    }

    /// <summary>
    /// Whether it opens on some day for one of these ways of serving, which a branch needs to be in service: with the
    /// hours of a day of work, and with the ones that are still ahead of it.
    /// </summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers, DateOnly today) => Week.OpensFor(offers, today);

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
        var timetable = AsTimetable(branch.HasStops);
        var accepted = WeeklyPlanning.Accepts(hours, timetable, branch.IsInService, offers);
        if (accepted.IsFailure)
            return accepted;

        var today = timetable.DayOf(now);
        TakeNextHours(today);
        return TellTheWeek(Week.Plan(hours, AsTimetable(branch.HasStops), today), branch.IsInService, now);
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
        var accepted = WeeklyPlanning.AcceptsNext(next, timetable, today, branch.IsInService, offers);
        if (accepted.IsFailure)
            return accepted;

        TakeNextHours(today);
        return TellTheWeek(Week.PlanNext(next, AsTimetable(branch.HasStops), today), branch.IsInService, now);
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
        return TellTheWeek(Week.UnplanNext(isInService, offers, AsTimetable(hasStops: false), today), isInService, now);
    }

    /// <summary>
    /// The hour its day of work ends, from the next one on: what is sold tonight is of the day it was going to be of.
    /// </summary>
    public Result EndDayAt(TimeOnly end, ScheduledBranch branch, DateTimeOffset now)
    {
        var changed = DayRules.EndDayAt(end, AsTimetable(branch.HasStops), now);
        if (changed is { IsSuccess: true, Value: true } && NextHours is null)
            HoursLookedAtWith = end;

        return TellIfChanged(changed, branch.IsInService, now);
    }

    /// <summary>Says what a day is like, whole.</summary>
    /// <param name="date">The day and its plan.</param>
    /// <param name="loading">What is done with what was said of it before.</param>
    /// <param name="branch">What its branch is.</param>
    /// <param name="now">The instant.</param>
    public Result Load(SpecialDate date, Loading loading, ScheduledBranch branch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(date);
        return TellTheDays(DateCalendar.Load(date, loading, AsTimetable(branch.HasStops), now), branch, now);
    }

    /// <summary>That day is as any other again.</summary>
    public Result Unload(DateOnly day, bool isInService, DateTimeOffset now) =>
        TellIfChanged(DateCalendar.Unload(day, AsTimetable(hasStops: false).DayOf(now)), isInService, now);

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
        var accepted = DateCalendar.AcceptsAnswer(holiday, loading, AsTimetable(branch.HasStops).DayOf(now));
        if (accepted.IsFailure)
            return accepted;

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
        return DateCalendar.Stands(holiday, answer);
    }

    /// <summary>What does not come back when its branch goes on the road.</summary>
    public LostHours LostOnTheRoad(DateTimeOffset now)
    {
        var today = AsTimetable(hasStops: false).DayOf(now);
        var (hours, next) = HoursOn(today);
        return new(
            hours is not null,
            next is not null,
            DateCalendar.From(today).Count(date => !date.Plan.IsClosed),
            PeriodCalendar.From(today).Count(period => period.Hours is not null)
        );
    }

    /// <summary>
    /// That holiday is not that day any more, or not in the city of the branch. What was loaded for it stays, and is
    /// marked for somebody to look at. It says whether there was anything to mark.
    /// </summary>
    public bool LookAgainAt(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return DateCalendar.Mark(holiday, needsReview: true);
    }

    /// <summary>That holiday is that day after all, so nobody has to look at what was loaded for it.</summary>
    public void IsKeptAfterAll(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        DateCalendar.Mark(holiday, needsReview: false);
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
        var hadNoEnd = PeriodCalendar.HasNoEnd(period.Id);
        var changed = PeriodCalendar.Load(period, loading, AsTimetable(branch.HasStops), now);
        var told = TellTheDays(changed, branch, now);
        if (changed is { IsSuccess: true, Value: true } && period.LastDay is null && !hadNoEnd)
            Raise(new ScheduleClosedWithoutEnd(Id, now));

        return told;
    }

    /// <summary>
    /// Those days are as any others again. One that began ends yesterday: the days that passed stay as they were.
    /// </summary>
    public Result Unload(PeriodId id, bool isInService, DateTimeOffset now) =>
        TellIfChanged(PeriodCalendar.Unload(id, AsTimetable(hasStops: false).DayOf(now)), isInService, now);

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
        Week = Week with { Hours = null, Next = null };
        DateCalendar.KeepOnlyClosed();
        PeriodCalendar.KeepOnlyClosed();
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
        else
            DayRules.MoveTo(zone, today);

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

    /// <summary>Once their day came, the next hours are the normal ones.</summary>
    private void TakeNextHours(DateOnly today) => Week = Week.On(today, DayRules.Last.EndsAt);

    /// <summary>Keeps the weeks as they are now. To have looked at the same one again is no news.</summary>
    private Result TellTheWeek(Result<WeeklyPlanning> planned, bool isInService, DateTimeOffset now)
    {
        if (planned.IsFailure)
            return planned.Error;

        var isNews = planned.Value != Week with { LookedAtWith = planned.Value.LookedAtWith };
        Week = planned.Value;
        return TellIfChanged(isNews, isInService, now);
    }

    /// <summary>
    /// What changed of its dates and its periods reaches its openings: those of a food truck may have been there only
    /// by a stop of a day that is closed now.
    /// </summary>
    private Result TellTheDays(Result<bool> changed, ScheduledBranch branch, DateTimeOffset now)
    {
        if (changed is { IsSuccess: true, Value: true })
            LiveLog.EndOpeningsWithNoStop(AsTimetable(branch.HasStops), now);

        return TellIfChanged(changed, branch.IsInService, now);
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

    private Result TellIfChanged(Result<bool> changed, bool isInService, DateTimeOffset now)
    {
        if (changed.IsFailure)
            return changed.Error;

        if (changed.Value)
            Tell(isInService, now);

        return Result.Success;
    }

    private void Tell(bool isInService, DateTimeOffset now)
    {
        if (isInService)
            Raise(new ScheduleChanged(Id, now, FactsAt(now)));
    }
}
