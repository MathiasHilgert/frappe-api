namespace Frappe.Branches.Domain.Timetables;

/// <summary>When a food truck is somewhere: on one date, or on the same day of every week.</summary>
internal sealed record Stop
{
    private Stop(
        DayOfWeek? weekday,
        DateOnly firstDay,
        DateOnly? lastDay,
        Shift shift,
        IReadOnlySet<DateOnly> cancelled
    )
    {
        Weekday = weekday;
        FirstDay = firstDay;
        LastDay = lastDay;
        Shift = shift;
        Cancelled = cancelled;
    }

    /// <summary>None for the one of a single date.</summary>
    public DayOfWeek? Weekday { get; }

    public DateOnly FirstDay { get; }

    /// <summary>None for a weekly one that nobody ended.</summary>
    public DateOnly? LastDay { get; }

    public Shift Shift { get; }

    /// <summary>The days a weekly one does not go.</summary>
    public IReadOnlySet<DateOnly> Cancelled { get; }

    public static Stop Once(DateOnly day, Shift shift) => new(weekday: null, day, day, shift, new HashSet<DateOnly>());

    public static Stop Weekly(
        DayOfWeek weekday,
        DateOnly firstDay,
        DateOnly? lastDay,
        Shift shift,
        IReadOnlySet<DateOnly> cancelled
    ) => new(weekday, firstDay, lastDay, shift, cancelled);

    public bool IsOn(DateOnly day) =>
        FirstDay <= day
        && !(day > LastDay)
        && (Weekday is null || Weekday == day.DayOfWeek)
        && !Cancelled.Contains(day);

    public bool Equals(Stop? other) =>
        other is not null
        && Weekday == other.Weekday
        && FirstDay == other.FirstDay
        && LastDay == other.LastDay
        && Shift == other.Shift
        && Cancelled.SetEquals(other.Cancelled);

    public override int GetHashCode() => HashCode.Combine(Weekday, FirstDay, LastDay, Shift);
}
