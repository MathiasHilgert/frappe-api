using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>When it is open on one day. Closed and all day are said as such, and never as a pair of hours.</summary>
internal sealed class DayHours : IEquatable<DayHours>
{
    public const int MaxShifts = 6;

    private DayHours(bool isAllDay, IReadOnlyList<Shift> shifts)
    {
        IsAllDay = isAllDay;
        Shifts = shifts;
    }

    public static DayHours Closed { get; } = new(isAllDay: false, []);

    /// <summary>From where the day of work before it ends to its own end.</summary>
    public static DayHours AllDay { get; } = new(isAllDay: true, []);

    public bool IsAllDay { get; }

    /// <summary>In order. None when it is closed, and none when it is open all day.</summary>
    public IReadOnlyList<Shift> Shifts { get; }

    public bool IsClosed => !IsAllDay && Shifts.Count == 0;

    /// <summary>Two shifts may touch: they are one with no closing in between.</summary>
    public static Result<DayHours> Create(IReadOnlyList<Shift> shifts)
    {
        ArgumentNullException.ThrowIfNull(shifts);
        if (shifts.Count == 0)
            return TimetableErrors.NoShifts;

        if (shifts.Count > MaxShifts)
            return TimetableErrors.TooManyShifts;

        Shift[] inOrder = [.. shifts.OrderBy(shift => shift.StartMinute)];
        foreach (var (before, after) in inOrder.Zip(inOrder.Skip(1)))
        {
            if (after.StartMinute < before.EndMinute)
                return TimetableErrors.Overlap(before, after);
        }

        return new DayHours(isAllDay: false, inOrder);
    }

    public static DayHours FromStorage(IReadOnlyList<Shift> shifts) => new(isAllDay: false, shifts);

    /// <summary>
    /// What the stops of a day make of it. Whether two of them overlap was looked at when each was loaded.
    /// </summary>
    public static DayHours OfStops(IEnumerable<Stop> stops) =>
        new(isAllDay: false, [.. stops.Select(stop => stop.Shift).OrderBy(shift => shift.StartMinute)]);

    /// <summary>
    /// When it is open in a day of work, in the minutes since the midnight it starts with. Two shifts that touch are
    /// one opening.
    /// </summary>
    public IEnumerable<(int Start, int End)> OpenIn(DayLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        if (IsAllDay)
            return [limits.Minutes];

        List<(int Start, int End)> open = [];
        foreach (var shift in Shifts)
        {
            if (open.Count > 0 && open[^1].End == shift.StartMinute)
                open[^1] = (open[^1].Start, shift.EndMinute);
            else
                open.Add((shift.StartMinute, shift.EndMinute));
        }

        return open;
    }

    /// <summary>The shifts that a day of work with these limits would cut.</summary>
    public IEnumerable<Shift> CutBy(DayLimits limits) => Shifts.Where(shift => !shift.FitsIn(limits));

    public bool Equals(DayHours? other) =>
        other is not null && IsAllDay == other.IsAllDay && Shifts.SequenceEqual(other.Shifts);

    public override bool Equals(object? obj) => Equals(obj as DayHours);

    public override int GetHashCode() =>
        HashCode.Combine(IsAllDay, Shifts.Count, IsClosed || IsAllDay ? null : Shifts[0]);
}
