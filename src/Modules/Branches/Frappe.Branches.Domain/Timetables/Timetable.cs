using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>Everything that was loaded about the time of a branch, and what each day of work gets from it.</summary>
/// <param name="OpensOnlyAtStops">
/// Whether it is a food truck, which its type says. It is never open without a place, so nothing but a stop opens it: a date
/// and a period only close it.
/// </param>
/// <param name="Rules">Which day of work each instant is of. There is always one, and the first counts since ever.</param>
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

    /// <summary>The rule that whatever is loaded now has to follow: the one that is about to count, if there is one.</summary>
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
    /// The instants of a day of work: from the end of the one before to its own. So every instant is of one day, and of one
    /// only, also on the day the rule changes.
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
    /// Whether a week may be loaded: no shift passes the end of the day of work. One loaded today for a rule that counts from
    /// tomorrow is served whole from then on, and tonight is cut where its day still ends.
    /// </summary>
    public Result Accepts(Hours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        return OpensOnlyAtStops
            ? TimetableErrors.OnlyStops
            : Fits(hours.CutBy(DayLimits.Of(LastRule), EveryDay), DayLimits.Of(LastRule));
    }

    /// <summary>
    /// Whether a date may be loaded. One with hours says the ones of every way of serving that has its own, and follows the
    /// rule of its own day: it is served once.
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

    /// <summary>Whether a stop may be loaded: it is over before its day of work is. Whether it meets another is not looked at here.</summary>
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
        var today = DayOf(now);
        return stop.IsOn(today) && ZoneOf(today).InstantOf(today, stop.Shift.EndMinute) <= now;
    }

    /// <summary>
    /// The stop a food truck is at, at an instant that it is open: the one of that hour, or the one that somebody made longer. None
    /// when it is at none.
    /// </summary>
    public Stop? StopAt(DateTimeOffset instant)
    {
        var day = DayOf(instant);
        var zone = ZoneOf(day);
        return Stops.Where(stop => stop.IsOn(day)).MinBy(stop => Away(stop.Shift));

        // How far it is from its hours. The one that ends at an instant is a little further than the one that starts there.
        TimeSpan Away(Shift shift)
        {
            var (from, to) = (zone.InstantOf(day, shift.StartMinute), zone.InstantOf(day, shift.EndMinute));
            if (instant < from)
                return from - instant;

            return instant < to ? TimeSpan.Zero : instant - to + TimeSpan.FromTicks(1);
        }
    }

    /// <summary>Whether what a period says may be loaded. Whether it has the days of another one is not looked at here.</summary>
    public Result Accepts(Period period)
    {
        ArgumentNullException.ThrowIfNull(period);
        if (period.Hours is not { } hours)
            return Result.Success;

        if (OpensOnlyAtStops)
            return TimetableErrors.OnlyStops;

        return MissingFrom(period.Days, hours.WithTheirOwn) is { Count: > 0 } missing
            ? TimetableErrors.ServicesMissing(missing)
            : Fits(hours.CutBy(DayLimits.Of(LastRule), period.Days), DayLimits.Of(LastRule));
    }

    /// <summary>
    /// Whether the day of work may follow another rule from a day on. One that would cut something that is still to come names
    /// it, and says where it was loaded.
    /// </summary>
    public Result Accepts(DayRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var limits = DayLimits.Of(rule);
        LoadedShift[] cut =
        [
            .. Hours is null || Next?.From <= rule.From
                ? []
                : Hours.CutBy(limits, new(rule.From, Next?.From.AddDays(-1))),
            .. Next?.Hours.CutBy(limits, new(Later(Next.From), Last: null), $"from {Text(Next.From)} on") ?? [],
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
