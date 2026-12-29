using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>Everything that was loaded about the time of a branch, and what each day of work gets from it.</summary>
/// <param name="Rules">Which day of work each instant is of. There is always one, and the first counts since ever.</param>
/// <param name="Hours">The normal week. None while nobody loaded it, and for a food truck.</param>
/// <param name="Next">The hours that count from a day to come.</param>
/// <param name="Dates">The days that are not like the others, and the plan of each.</param>
/// <param name="Periods">Days in a row that are closed or have hours of their own. No two hold the same day.</param>
/// <param name="Stops">Where a food truck is, and when.</param>
/// <param name="Live">What was changed at the moment.</param>
internal sealed record Timetable(
    IReadOnlyList<DayRule> Rules,
    Hours? Hours,
    NextHours? Next,
    IReadOnlyDictionary<DateOnly, DayPlan> Dates,
    IReadOnlyList<Period> Periods,
    IReadOnlyList<Stop> Stops,
    IReadOnlyList<LiveChange> Live
)
{
    /// <summary>
    /// Whether it opens only where it stops. It is never open without a place, so nothing but a stop opens it: a date and a
    /// period only close it.
    /// </summary>
    public bool OpensOnlyAtStops => Hours is null && Next is null;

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
        if (Dates.TryGetValue(day, out var plan))
            return (OpeningLayer.Date, OpensOnlyAtStops ? DayHours.Closed : plan.HoursOf(service));

        if (Periods.FirstOrDefault(period => period.Holds(day)) is { } period)
        {
            var own = OpensOnlyAtStops ? null : period.Hours;
            return (OpeningLayer.Period, own?.WeekOf(service)[day.DayOfWeek] ?? DayHours.Closed);
        }

        if (OpensOnlyAtStops)
            return (OpeningLayer.Stop, DayHours.OfStops(Stops.Where(stop => stop.IsOn(day))));

        return (OpeningLayer.Week, UsualOf(day)?.WeekOf(service)[day.DayOfWeek] ?? DayHours.Closed);
    }

    /// <summary>How long before it closes on a day of work the last order is taken.</summary>
    public LastOrder LastOrderOf(DateOnly day, Service? service) =>
        (Periods.FirstOrDefault(period => period.Holds(day))?.Hours ?? UsualOf(day))?.LastOrderOf(service)
        ?? LastOrder.AtClosing;

    /// <summary>Whether a week may be loaded: no shift passes the end of the day of work.</summary>
    public Result Accepts(Hours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        return FitsInADay(hours.CutBy(LastRule.EndsAt));
    }

    /// <summary>Whether a date may be loaded. One with hours says the ones of every way of serving that has its own.</summary>
    public Result Accepts(SpecialDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        if (!date.Plan.IsClosed && MissingFrom(date.Day, date.Plan.Services.Keys) is { Count: > 0 } missing)
            return TimetableErrors.ServicesMissing(missing);

        return FitsInADay(date.Plan.CutBy(LastRule.EndsAt, Text(date.Day)));
    }

    /// <summary>Whether a period may be loaded, next to the ones there are.</summary>
    public Result Accepts(Period period)
    {
        ArgumentNullException.ThrowIfNull(period);
        if (period.Hours is not { } hours)
            return Result.Success;

        return MissingFrom(period.FirstDay, hours.WithTheirOwn) is { Count: > 0 } missing
            ? TimetableErrors.ServicesMissing(missing)
            : FitsInADay(hours.CutBy(LastRule.EndsAt));
    }

    /// <summary>Whether the day of work may follow another rule. One that would cut what is loaded names it.</summary>
    public Result Accepts(DayRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        LoadedShift[] cut =
        [
            .. Hours is null || Next?.From <= rule.From ? [] : Hours.CutBy(rule.EndsAt),
            .. Next?.Hours.CutBy(rule.EndsAt) ?? [],
            .. Dates
                .Where(date => date.Key >= rule.From)
                .OrderBy(date => date.Key)
                .SelectMany(date => date.Value.CutBy(rule.EndsAt, Text(date.Key))),
            .. Periods
                .Where(period => !(period.LastDay < rule.From))
                .SelectMany(period => period.Hours?.CutBy(rule.EndsAt) ?? []),
            .. Stops
                .Where(stop => !(stop.LastDay < rule.From) && !stop.Shift.FitsIn(rule.EndsAt))
                .Select(stop => new LoadedShift(
                    stop.Shift,
                    stop.Weekday?.ToString() ?? Text(stop.FirstDay),
                    Service: null
                )),
        ];
        return cut.Length == 0 ? Result.Success : TimetableErrors.DayEndCrosses(rule.EndsAt, cut);
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Result FitsInADay(IEnumerable<LoadedShift> cut) =>
        cut.FirstOrDefault() is { } first ? TimetableErrors.PastDayEnd(first, LastRule.EndsAt) : Result.Success;

    private List<Service> MissingFrom(DateOnly day, IEnumerable<Service> said) =>
        [.. (UsualOf(day)?.WithTheirOwn ?? []).Except(said)];

    private Hours? UsualOf(DateOnly day) => Next is not null && Next.From <= day ? Next.Hours : Hours;

    /// <summary>A day before every rule follows the first one.</summary>
    private DayRule RuleOf(DateOnly day) =>
        Rules.Where(rule => rule.From <= day).MaxBy(rule => rule.From) ?? Rules.MinBy(rule => rule.From)!;
}
