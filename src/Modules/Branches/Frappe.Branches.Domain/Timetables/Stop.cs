using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>When and where a food truck is somewhere: on one date, or on the same day of every week.</summary>
internal sealed record Stop
{
    private Stop(
        StopId id,
        DayOfWeek? weekday,
        DateOnly firstDay,
        DateOnly? lastDay,
        TimeOnly from,
        TimeOnly to,
        LocalityCode locality,
        bool isPublic
    )
    {
        Id = id;
        Weekday = weekday;
        FirstDay = firstDay;
        LastDay = lastDay;
        From = from;
        To = to;
        Locality = locality;
        IsPublic = isPublic;
    }

    public StopId Id { get; private init; }

    /// <summary>None for the one of a single date.</summary>
    public DayOfWeek? Weekday { get; private init; }

    public DateOnly FirstDay { get; private init; }

    /// <summary>None for a weekly one that nobody ended.</summary>
    public DateOnly? LastDay { get; private init; }

    public TimeOnly From { get; private init; }

    public TimeOnly To { get; private init; }

    public LocalityCode Locality { get; private init; }

    /// <summary>It may be the home of somebody.</summary>
    public StopPlace Place { get; private init; } = null!;

    /// <summary>Whether others see the place. Whoever loads it says so: nothing is told by silence.</summary>
    public bool IsPublic { get; private init; }

    /// <summary>The days a weekly one does not go, in order.</summary>
    [Auditable]
    public IReadOnlyList<DateOnly> Cancelled { get; private init; } = [];

    /// <summary>
    /// The stop it was written apart from, when it is what is left of one that changed. None for the rest.
    /// </summary>
    public StopId? PartOf { get; private init; }

    /// <summary>The same for a stop and for all that was written apart from it, wherever each is.</summary>
    public StopId Root => PartOf ?? Id;

    public Shift Shift => Shift.Create(From, To).Value;

    public static Stop Once(StopId id, DateOnly day, Shift shift, StopSpot spot) =>
        Of(id, weekday: null, day, day, shift, spot);

    /// <summary>The same day of every week, from a day on. One that would never go is a mistake.</summary>
    public static Result<Stop> Weekly(
        StopId id,
        DayOfWeek weekday,
        DateOnly firstDay,
        DateOnly? lastDay,
        Shift shift,
        StopSpot spot
    )
    {
        if (lastDay < firstDay || !new DaySpan(firstDay, lastDay).Has(weekday))
            return StopErrors.Never;

        return Of(id, weekday, firstDay, lastDay, shift, spot);
    }

    public bool IsOn(DateOnly day) => WouldGoOn(day) && !Cancelled.Contains(day);

    /// <summary>Whether it goes that day, or did until somebody cancelled it.</summary>
    public bool WouldGoOn(DateOnly day) =>
        FirstDay <= day && !(day > LastDay) && (Weekday is null || Weekday == day.DayOfWeek);

    /// <summary>The first day it goes, from one on. None when it goes no more.</summary>
    public DateOnly? NextOn(DateOnly from)
    {
        var day = from > FirstDay ? from : FirstDay;
        if (Weekday is { } weekday)
            day = day.AddDays(((int)weekday - (int)day.DayOfWeek + 7) % 7);

        while (Cancelled.Contains(day))
            day = day.AddDays(7);

        return IsOn(day) ? day : null;
    }

    /// <summary>Whether they would have it in two places at once on some day, from one on.</summary>
    public bool Meets(Stop other, DateOnly from)
    {
        ArgumentNullException.ThrowIfNull(other);
        var (mine, theirs) = (Shift, other.Shift);
        if (mine.StartMinute >= theirs.EndMinute || theirs.StartMinute >= mine.EndMinute)
            return false;

        if (Weekday is not null && other.Weekday is not null && Weekday != other.Weekday)
            return false;

        for (var day = NextOn(from); day is { } one && !(one > other.LastDay); day = NextOn(one.AddDays(1)))
        {
            if (other.IsOn(one))
                return true;
        }

        return false;
    }

    /// <summary>The same one without a day, or with it again.</summary>
    public Stop Cancelling(DateOnly day, bool isCancelled) =>
        this with
        {
            Cancelled = [.. Cancelled.Where(one => one != day).Concat(isCancelled ? [day] : []).Order()],
        };

    /// <summary>
    /// The same one with the days that were cancelled before and it still goes, and of the same stop.
    /// </summary>
    public Stop Keeping(Stop before)
    {
        ArgumentNullException.ThrowIfNull(before);
        return this with
        {
            PartOf = before.PartOf,
            Cancelled = Weekday is null ? [] : [.. before.Cancelled.Where(WouldGoOn)],
        };
    }

    /// <summary>
    /// This one, said in another way after it was somewhere: where it was, with an id of its own, and the new one from
    /// the next day on. Nothing goes on when the new one had no day left.
    /// </summary>
    /// <param name="said">What it is now.</param>
    /// <param name="passed">What is left of this one.</param>
    /// <param name="from">The first day it may go, after the last one of that.</param>
    public (Stop Passed, Stop? Going) Becoming(Stop said, Stop passed, DateOnly from)
    {
        ArgumentNullException.ThrowIfNull(said);
        ArgumentNullException.ThrowIfNull(passed);
        var after = passed.LastDay!.Value.AddDays(1);
        return (
            passed with
            {
                Id = StopId.New(),
                PartOf = Root,
            },
            said.StartingOn(from > after ? from : after)?.Keeping(this)
        );
    }

    /// <summary>The same one from a day on, when it was to start before. None when it would go on no day.</summary>
    public Stop? StartingOn(DateOnly day)
    {
        var later = FirstDay >= day ? this : this with { FirstDay = day };
        return later.NextOn(later.FirstDay) is null ? null : later;
    }

    /// <summary>The same one, whose place nobody else sees.</summary>
    public Stop Hidden() => this with { IsPublic = false };

    /// <summary>The same one, whose place others see.</summary>
    public Stop Shown() => this with { IsPublic = true };

    /// <summary>Whether it is the same one, but for the day that it ends.</summary>
    public bool OnlyEndsAnotherDayThan(Stop other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return this with { LastDay = other.LastDay, Cancelled = other.Cancelled } == other;
    }

    /// <summary>A weekly one that goes no more from a day on.</summary>
    public Stop EndingBefore(DateOnly day) =>
        this with
        {
            LastDay = day.AddDays(-1),
            Cancelled = [.. Cancelled.Where(one => one < day)],
        };

    public bool Equals(Stop? other) =>
        other is not null
        && Id == other.Id
        && Weekday == other.Weekday
        && FirstDay == other.FirstDay
        && LastDay == other.LastDay
        && Shift == other.Shift
        && Locality == other.Locality
        && Place == other.Place
        && IsPublic == other.IsPublic
        && Cancelled.SequenceEqual(other.Cancelled);

    public override int GetHashCode() => HashCode.Combine(Id, Weekday, FirstDay, LastDay, From, To);

    private static Stop Of(
        StopId id,
        DayOfWeek? weekday,
        DateOnly firstDay,
        DateOnly? lastDay,
        Shift shift,
        StopSpot spot
    ) => new(id, weekday, firstDay, lastDay, shift.From, shift.To, spot.Locality, spot.IsPublic) { Place = spot.Place };
}
