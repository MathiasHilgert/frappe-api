using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// A part of the day with a name, such as lunch, on some days of the week. It informs, and opens or closes nothing.
/// </summary>
internal sealed record Moment
{
    private Moment(MomentCode code, IReadOnlyList<DayOfWeek> days, Shift shift)
    {
        Code = code;
        Days = days;
        Shift = shift;
    }

    public MomentCode Code { get; }

    /// <summary>From Monday to Sunday.</summary>
    public IReadOnlyList<DayOfWeek> Days { get; }

    /// <summary>
    /// When it is. What starts before the hour its day of work ends is of its night, as all that is sold then: 01:00 of
    /// a Friday is the one from Friday to Saturday.
    /// </summary>
    public Shift Shift { get; }

    public static Result<Moment> Create(MomentCode code, IReadOnlyCollection<DayOfWeek> days, Shift shift)
    {
        ArgumentNullException.ThrowIfNull(days);
        return days.Count == 0
            ? TimetableErrors.MomentWithNoDays
            : new Moment(code, [.. Week.Days.Where(days.Contains)], shift);
    }

    public static Moment FromStorage(MomentCode code, IReadOnlyList<DayOfWeek> days, Shift shift) =>
        new(code, days, shift);

    /// <summary>Whether it starts after the midnight its day of work goes on past.</summary>
    public bool IsAfterMidnight(DayLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        return Shift.From < limits.EndsAt;
    }

    /// <summary>From its start to its end, since the midnight its day starts with.</summary>
    public (int Start, int End) MinutesIn(DayLimits limits)
    {
        var night = IsAfterMidnight(limits) ? (int)TimeSpan.FromDays(1).TotalMinutes : 0;
        return (Shift.StartMinute + night, Shift.EndMinute + night);
    }

    public bool Equals(Moment? other) =>
        other is not null && Code == other.Code && Shift == other.Shift && Days.SequenceEqual(other.Days);

    public override int GetHashCode() => HashCode.Combine(Code, Shift, Days.Count);
}
