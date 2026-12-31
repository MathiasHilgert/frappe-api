using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>Everything that was loaded about the time of a branch, and what each day of work gets from it.</summary>
/// <param name="OpensOnlyAtStops">
/// Whether it is a food truck, which its type says. It is never open without a place, so nothing but a stop opens it: a
/// date and a period only close it.
/// </param>
/// <param name="Rules">Which day of work each instant is of. There is always one, and the first counts since
/// ever.</param>
/// <param name="Hours">The normal week. None while nobody loaded it, and for a food truck.</param>
/// <param name="Next">The hours that count from a day to come.</param>
/// <param name="Dates">The days that are not like the others.</param>
/// <param name="Periods">Days in a row that are closed or have hours of their own. No two hold the same day.</param>
/// <param name="Stops">Where a food truck is, and when.</param>
/// <param name="Live">What was changed at the moment.</param>
internal sealed record Timetable(
    bool OpensOnlyAtStops,
    IReadOnlyList<DayRule> Rules,
    Hours? Hours,
    NextHours? Next,
    IReadOnlyDictionary<DateOnly, SpecialDate> Dates,
    IReadOnlyList<Period> Periods,
    IReadOnlyList<Stop> Stops,
    IReadOnlyList<LiveChange> Live
)
{
    private static readonly DaySpan EveryDay = new(DateOnly.MinValue, Last: null);

    /// <summary>
    /// The rule that whatever is loaded now has to follow: the one that is about to count, if there is one.
    /// </summary>
    public DayRule LastRule => Rules.MaxBy(rule => rule.From)!;

    /// <summary>The last day anything loaded speaks of. After it each week is like the one before.</summary>
    public DateOnly LastDaySaid =>
        Rules
            .Select(rule => rule.From)
            .Concat(Next is null ? [] : [Next.From])
            .Concat(Dates.Keys)
            .Concat(Periods.Select(period => period.LastDay ?? period.FirstDay))
            .Concat(Stops.Select(stop => stop.LastDay ?? stop.FirstDay))
            .Concat(Stops.SelectMany(stop => stop.Cancelled))
            .Max();

    /// <summary>
    /// The instants of a day of work: from the end of the one before to its own. So every instant is of one day, and of
    /// one only, also on the day the rule changes.
    /// </summary>
    public (DateTimeOffset Start, DateTimeOffset End) BoundsOf(DateOnly day) =>
        (RuleOf(day.AddDays(-1)).EndOf(day.AddDays(-1)), RuleOf(day).EndOf(day));

    /// <summary>The time zone a day of work is in.</summary>
    public LocalZone ZoneOf(DateOnly day) => RuleOf(day).Zone;

    /// <summary>An instant with the offset that the clocks of the branch have then.</summary>
    public DateTimeOffset ThereAt(DateTimeOffset instant) => ZoneOf(DayOf(instant)).There(instant);

    /// <summary>The instant that a clock on the wall of the branch shows this.</summary>
    public DateTimeOffset InstantOf(DateTime clock)
    {
        var (day, minute) = (DateOnly.FromDateTime(clock), (clock.Hour * 60) + clock.Minute);

        // The small hours are of the day before, and that one may be in another zone.
        var night = ZoneOf(day.AddDays(-1)).InstantOf(day, minute);
        return DayOf(night) < day ? night : ZoneOf(day).InstantOf(day, minute);
    }

    /// <summary>The day of work an instant is of.</summary>
    public DateOnly DayOf(DateTimeOffset instant)
    {
        var day = DateOnly.FromDateTime(LastRule.Zone.ClockAt(instant)).AddDays(1);
        while (BoundsOf(day).Start > instant)
            day = day.AddDays(-1);

        return day;
    }

    /// <summary>
    /// The hours of a day of work, from the most precise layer that speaks of it. That one replaces the whole day: they
    /// never mix.
    /// </summary>
    public (OpeningLayer Layer, DayHours Hours) HoursOf(DateOnly day, Service? service)
    {
        if (Dates.TryGetValue(day, out var date))
            return (OpeningLayer.Date, OpensOnlyAtStops ? DayHours.Closed : date.Plan.HoursOf(service));

        if (Periods.FirstOrDefault(period => period.Holds(day)) is { } period)
        {
            var own = OpensOnlyAtStops ? null : period.Hours;
            return (OpeningLayer.Period, own?.WeekOf(service)[day.DayOfWeek] ?? DayHours.Closed);
        }

        if (OpensOnlyAtStops)
            return (OpeningLayer.Stop, DayHours.OfStops(Stops.Where(stop => stop.IsOn(day))));

        return (OpeningLayer.Week, UsualOf(day)?.WeekOf(service)[day.DayOfWeek] ?? DayHours.Closed);
    }

    /// <summary>
    /// The moments of a day of work, cut to it and to what is open on it: a holiday with shorter hours needs nobody to
    /// load them again. One that a closing splits is told in its parts.
    /// </summary>
    public IReadOnlyList<MomentOfADay> MomentsOf(DateOnly day)
    {
        if (OpensOnlyAtStops || UsualOf(day) is not { Moments: { Count: > 0 } moments })
            return [];

        var zone = ZoneOf(day);
        var limits = LimitsOf(day);
        var open = HoursOf(day, service: null).Hours.OpenIn(limits).ToList();
        return
        [
            .. from moment in moments
            where moment.Days.Contains(day.DayOfWeek)
            let said = moment.MinutesIn(limits)
            from opening in open
            let start = Math.Max(Math.Max(opening.Start, said.Start), limits.Minutes.Start)
            let end = Math.Min(Math.Min(opening.End, said.End), limits.Minutes.End)
            where start < end
            orderby start
            select new MomentOfADay(moment.Code, zone.InstantOf(day, start), zone.InstantOf(day, end)),
        ];
    }

    /// <summary>Why a day of work is closed, when whoever closed that date or that period said it.</summary>
    public ClosingReasonCode? ReasonOf(DateOnly day) =>
        Dates.TryGetValue(day, out var date)
            ? date.Reason
            : Periods.FirstOrDefault(period => period.Holds(day))?.Reason;

    /// <summary>How long before it closes on a day of work the last order is taken.</summary>
    public LastOrder LastOrderOf(DateOnly day, Service? service) =>
        (Periods.FirstOrDefault(period => period.Holds(day))?.Hours ?? UsualOf(day))?.LastOrderOf(service)
        ?? LastOrder.AtClosing;

    /// <summary>
    /// Whether a week may be loaded: no shift passes the end of the day of work. One loaded today for a rule that
    /// counts from tomorrow is served whole from then on, and tonight is cut where its day still ends.
    /// </summary>
    public Result Accepts(Hours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        if (OpensOnlyAtStops)
            return TimetableErrors.OnlyStops;

        var limits = DayLimits.Of(LastRule);
        var fits = Fits(hours.CutBy(limits, EveryDay), limits);
        return fits.IsFailure ? fits : Holds(hours, limits);
    }

    /// <summary>
    /// Whether a date may be loaded. One with hours says the ones of every way of serving that has its own, and follows
    /// the rule of its own day: it is served once.
    /// </summary>
    public Result Accepts(SpecialDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        if (date.Plan.IsClosed)
            return Result.Success;

        if (OpensOnlyAtStops)
            return TimetableErrors.OnlyStops;

        if (MissingFrom(new(date.Day, date.Day), date.Plan.Services.Keys) is { Count: > 0 } missing)
            return TimetableErrors.ServicesMissing(missing);

        var limits = LimitsOf(date.Day);
        return Fits(date.Plan.CutBy(limits, Text(date.Day)), limits);
    }

    /// <summary>
    /// Whether a stop may be loaded: it is over before its day of work is. Whether it meets another is not looked at
    /// here.
    /// </summary>
    public Result Accepts(Stop stop)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (!OpensOnlyAtStops)
            return StopErrors.NotAFoodTruck;

        var limits = stop.Weekday is null ? LimitsOf(stop.FirstDay) : DayLimits.Of(LastRule);
        return Fits(stop.Shift.FitsIn(limits) ? [] : [Loaded(stop)], limits);
    }

    /// <summary>Whether a stop of the day of work of an instant ended before it.</summary>
    public bool IsOver(Stop stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        return stop.IsOn(DayOf(now)) && HasLeft(stop, now);
    }

    /// <summary>Whether the hours of a stop ended on the day of work of an instant, also when it did not go.</summary>
    public bool HasLeft(Stop stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        var today = DayOf(now);
        return ZoneOf(today).InstantOf(today, stop.Shift.EndMinute) <= now;
    }

    /// <summary>
    /// What is left of a stop that is given up: the days that it was there. None when it was not there yet.
    /// </summary>
    public Stop? PassedOf(Stop stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        var today = DayOf(now);
        var next = IsOver(stop, now) ? today.AddDays(1) : today;
        if (stop.LastDay < next)
            return stop;

        return stop.FirstDay < next ? stop.EndingBefore(next) : null;
    }

    /// <summary>
    /// Whether a stop has no day left, though it was said to end later. One whose days are cancelled has: they may come
    /// back.
    /// </summary>
    public bool IsDone(Stop stop, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stop);
        var today = DayOf(now);
        var next = stop.WouldGoOn(today) && HasLeft(stop, now) ? today.AddDays(1) : today;
        var first = stop.FirstDay > next ? stop.FirstDay : next;
        return stop.LastDay < first || (stop.Weekday is { } weekday && !new DaySpan(first, stop.LastDay).Has(weekday));
    }

    /// <summary>
    /// What is left of a stop when it was somewhere: until the last day that it went, today too once it left. None when
    /// it never went.
    /// </summary>
    public Stop? VisitsOf(Stop stop, DateTimeOffset now) =>
        PassedOf(stop, now) is { } passed && passed.NextOn(passed.FirstDay) is not null ? passed : null;

    /// <summary>
    /// A stop, said in another way: where it was stays written, and the new one goes from today on, or from tomorrow
    /// when it says an hour of today that passed: if it was there already, it stays for today. So it does when it is
    /// there and goes to another day from now on. One that began and never went is not said to have gone either.
    /// </summary>
    /// <param name="before">What it was; none for a new one.</param>
    /// <param name="said">What it is now.</param>
    /// <param name="now">The instant.</param>
    public Result<(Stop? Passed, Stop Going)> Change(Stop? before, Stop said, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(said);

        // It never went and never goes, and nobody could change it nor take it away after.
        var today = DayOf(now);
        var isNew = said.Weekday is null || before is null || before.FirstDay > today;
        if (isNew && IsOver(said, now) && said.NextOn(today.AddDays(1)) is null)
            return StopErrors.Passed;

        if (before is null || before.FirstDay > today || said.OnlyEndsAnotherDayThan(before))
            return (null, said);

        // It is not said to be today at an hour that passed: it was not there. Where it is already, it stays for today.
        var next = HasLeft(said, now) ? today.AddDays(1) : today;
        var isLater = said.IsOn(today) ? next > today && said.Weekday is not null : true;
        var staysToday = isLater && IsThere(before, now);
        if (staysToday)
            next = today.AddDays(1);

        if ((staysToday ? before.EndingBefore(next) : VisitsOf(before, now)) is { } visits)
        {
            var (passed, going) = before.Becoming(said, visits, next);
            if (going is null || (!staysToday && visits.LastDay == before.LastDay))
                return StopErrors.Passed;

            return (passed, going);
        }

        if (said.Weekday is null)
            return (null, said);

        if (said.StartingOn(next) is not { } later)
            return StopErrors.Never;

        return (null, later.Keeping(before));
    }

    /// <summary>
    /// The stop a food truck is at, at an instant that it is open: the one of that hour, or the one that somebody made
    /// longer, where it stays until the next one that the opening reaches. None when it is at none.
    /// </summary>
    public Stop? StopAt(DateTimeOffset instant)
    {
        var day = DayOf(instant);
        var zone = ZoneOf(day);
        List<Stop> stops = [.. Stops.Where(stop => stop.IsOn(day))];
        var openings = OpeningsThatReach(instant);
        List<Stop> reached =
        [
            .. stops.Where(stop => openings.Exists(opening => opening.From <= To(stop) && From(stop) <= opening.End)),
        ];
        return reached.Where(stop => From(stop) <= instant).MaxBy(From) ?? reached.MinBy(From) ?? stops.MinBy(Away);

        DateTimeOffset From(Stop stop) => zone.InstantOf(day, stop.Shift.StartMinute);

        DateTimeOffset To(Stop stop) => zone.InstantOf(day, stop.Shift.EndMinute);

        // How far it is from its hours. The one that ends at an instant is a little further than the one that starts
        // there.
        TimeSpan Away(Stop stop)
        {
            if (instant < From(stop))
                return From(stop) - instant;

            return instant < To(stop) ? TimeSpan.Zero : instant - To(stop) + TimeSpan.FromTicks(1);
        }
    }

    /// <summary>
    /// Whether what a period says may be loaded. Whether it has the days of another one is not looked at here.
    /// </summary>
    public Result Accepts(Period period)
    {
        ArgumentNullException.ThrowIfNull(period);
        if (period.Hours is not { } hours)
            return Result.Success;

        if (OpensOnlyAtStops)
            return TimetableErrors.OnlyStops;

        if (hours.Moments.Count > 0)
            return TimetableErrors.MomentsOnlyInAWeek;

        if (MissingFrom(period.Days, hours.WithTheirOwn) is { Count: > 0 } missing)
            return TimetableErrors.ServicesMissing(missing);

        if (Rules.Count == 1)
            return Fits(hours.CutBy(DayLimits.Of(LastRule), period.Days), DayLimits.Of(LastRule));

        // The day before the last rule counts is still of the other one, and its first day begins where that one ended.
        foreach (var day in new[] { LastRule.From.AddDays(-1), LastRule.From }.Where(period.Holds))
        {
            var limits = LimitsOf(day);
            var fits = Fits(hours.CutBy(limits, new(day, day)), limits);
            if (fits.IsFailure)
                return fits;
        }

        var after = LastRule.From.AddDays(1);
        DaySpan rest = new(period.FirstDay > after ? period.FirstDay : after, period.LastDay);
        return Fits(hours.CutBy(DayLimits.Of(LastRule), rest), DayLimits.Of(LastRule));
    }

    /// <summary>
    /// Whether the dates and periods from a day on still say every way of serving that has hours of its own: one that
    /// got them later would be served at the hours of the branch.
    /// </summary>
    public Result StillSaysEveryService(DateOnly today)
    {
        var dates =
            from date in Dates.Values
            where date.Day >= today && !date.Plan.IsClosed
            orderby date.Day
            let missing = MissingFrom(new(date.Day, date.Day), date.Plan.Services.Keys)
            where missing.Count > 0
            select (Days: Text(date.Day), missing);
        var periods =
            from period in Periods
            where period.Hours is not null && !(period.LastDay < today)
            orderby period.FirstDay
            let missing = MissingFrom(period.Days, period.Hours!.WithTheirOwn)
            where missing.Count > 0
            select (Days: $"{Text(period.FirstDay)} to {Text(period.LastDay!.Value)}", missing);
        List<(string Days, List<Service> Missing)> left = [.. dates, .. periods];
        return left.Count == 0 ? Result.Success : TimetableErrors.LoadedWithoutServices(left);
    }

    /// <summary>
    /// Whether the day of work may follow another rule from a day on. One that would cut something that is still to
    /// come names it, and says where it was loaded.
    /// </summary>
    public Result Accepts(DayRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var limits = DayLimits.Of(rule);
        LoadedShift[] cut =
        [
            .. Hours is null || Next?.From <= rule.From
                ? []
                : CutOf(Hours, new(rule.From, Next?.From.AddDays(-1)), where: null),
            .. Next is null ? [] : CutOf(Next.Hours, new(Later(Next.From), Last: null), $"from {Text(Next.From)} on"),
            .. Dates
                .Where(date => date.Key >= rule.From)
                .OrderBy(date => date.Key)
                .SelectMany(date => date.Value.Plan.CutBy(LimitsOn(date.Key), Text(date.Key))),
            .. Periods
                .Where(period => !(period.LastDay < rule.From))
                .SelectMany(period =>
                    period.Hours?.CutBy(
                        limits,
                        new(Later(period.FirstDay), period.LastDay),
                        $"from {Text(period.FirstDay)} to {Text(period.LastDay!.Value)}"
                    )
                    ?? []
                ),
            .. Stops
                .Where(stop =>
                    IsStillToCome(stop) && !stop.Shift.FitsIn(stop.Weekday is null ? LimitsOn(stop.FirstDay) : limits)
                )
                .Select(Loaded),
        ];
        return cut.Length == 0 ? Result.Success : TimetableErrors.DayEndCrosses(rule.EndsAt, cut);

        IEnumerable<LoadedShift> CutOf(Hours hours, DaySpan days, string? where) =>
            [
                .. hours.CutBy(limits, days, where),
                .. Outside(hours, limits, before: DayLimits.Of(LastRule))
                    .Where(one => days.Has(one.Day))
                    .Select(one => new LoadedShift(
                        one.Moment.Shift,
                        string.Join(' ', new[] { $"{one.Moment.Code.Value} of {one.Day}", where }.OfType<string>()),
                        Service: null
                    )),
            ];

        DateOnly Later(DateOnly day) => day > rule.From ? day : rule.From;

        // The day it changes starts when the one before ends, which is still at the hour of before.
        DayLimits LimitsOn(DateOnly day) =>
            day == rule.From ? new(RuleOf(day.AddDays(-1)).EndsAt, rule.EndsAt) : limits;

        bool IsStillToCome(Stop stop)
        {
            DaySpan left = new(Later(stop.FirstDay), stop.LastDay);
            return !(stop.LastDay < rule.From) && (stop.Weekday is not { } weekday || left.Has(weekday));
        }
    }

    /// <summary>What a day of work follows. One before every rule follows the first.</summary>
    public DayRule RuleOf(DateOnly day) =>
        Rules.Where(rule => rule.From <= day).MaxBy(rule => rule.From) ?? Rules.MinBy(rule => rule.From)!;

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static LoadedShift Loaded(Stop stop) =>
        new(stop.Shift, $"stop of {stop.Weekday?.ToString() ?? Text(stop.FirstDay)}", Service: null);

    private static Result Fits(IEnumerable<LoadedShift> cut, DayLimits limits) =>
        cut.FirstOrDefault() is { } first ? TimetableErrors.PastDayEnd(first, limits) : Result.Success;

    private static Result Holds(Hours hours, DayLimits limits)
    {
        foreach (var (moment, day) in Outside(hours, limits, before: limits))
            return TimetableErrors.MomentOutside(moment, day, limits);

        return Result.Success;
    }

    /// <summary>
    /// The moments that are not inside the hours of a day of theirs, or that would go from the morning to the night, or
    /// back, with the day of work: nobody said that breakfast is at night.
    /// </summary>
    private static IEnumerable<(Moment Moment, DayOfWeek Day)> Outside(
        Hours hours,
        DayLimits limits,
        DayLimits before
    ) =>
        from moment in hours.Moments
        let said = moment.MinutesIn(limits)
        from day in moment.Days
        where
            moment.IsAfterMidnight(limits) != moment.IsAfterMidnight(before)
            || !hours.Week[day].OpenIn(limits).Any(open => open.Start <= said.Start && said.End <= open.End)
        select (moment, day);

    /// <summary>The extra openings of an instant, and the ones that go on from them or lead to them.</summary>
    private List<LiveChange> OpeningsThatReach(DateTimeOffset instant)
    {
        var left = Live.Where(change => change.IsOpen).ToList();
        List<LiveChange> reach = [.. left.Where(change => change.IsInForceAt(instant))];
        left.RemoveAll(reach.Contains);
        while (
            left.FindIndex(one => reach.Exists(other => one.From <= other.End && other.From <= one.End))
                is >= 0
                    and var next
        )
        {
            reach.Add(left[next]);
            left.RemoveAt(next);
        }

        return reach;
    }

    /// <summary>
    /// Whether a food truck is at a stop at an instant: in its hours, or before them when somebody opened early.
    /// </summary>
    private bool IsThere(Stop stop, DateTimeOffset now)
    {
        var today = DayOf(now);
        if (!stop.IsOn(today) || HasLeft(stop, now))
            return false;

        var isOpenedEarly = Live.Any(change => change.IsOpen && change.IsInForceAt(now)) && StopAt(now) == stop;
        return isOpenedEarly || ZoneOf(today).InstantOf(today, stop.Shift.StartMinute) <= now;
    }

    private DayLimits LimitsOf(DateOnly day) => new(RuleOf(day.AddDays(-1)).EndsAt, RuleOf(day).EndsAt);

    /// <summary>The ways of serving with hours of their own on some of these days that were not said.</summary>
    private List<Service> MissingFrom(DaySpan days, IEnumerable<Service> said)
    {
        var usual = UsualOf(days.First)?.WithTheirOwn ?? [];
        if (Next is not null && days.First < Next.From && !(Next.From > days.Last))
            usual = usual.Union(Next.Hours.WithTheirOwn).Order();

        return [.. usual.Except(said)];
    }

    private Hours? UsualOf(DateOnly day) => Next is not null && Next.From <= day ? Next.Hours : Hours;
}
