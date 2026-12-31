using System.Globalization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// From one hour to another. It belongs to the day it starts: one that ends at an hour before its start, or at
/// midnight, ends on the next day.
/// </summary>
internal sealed record Shift
{
    private const int MinutesOfADay = 24 * 60;

    private Shift(TimeOnly from, TimeOnly to)
    {
        From = from;
        To = to;
    }

    public TimeOnly From { get; }

    public TimeOnly To { get; }

    /// <summary>The minutes between the midnight its day starts with and its start.</summary>
    public int StartMinute => MinuteOf(From);

    /// <summary>
    /// The minutes between that same midnight and its end: more than a day when it ends on the next one.
    /// </summary>
    public int EndMinute => MinuteOf(To) + (To <= From ? MinutesOfADay : 0);

    public static Result<Shift> Create(TimeOnly from, TimeOnly to)
    {
        if (!IsWholeMinute(from) || !IsWholeMinute(to))
            return TimetableErrors.NotWholeMinutes;

        return from == to ? TimetableErrors.NoLength : new Shift(from, to);
    }

    /// <summary>From two hours as people write them.</summary>
    public static Result<Shift> Read(string? from, string? to)
    {
        var (start, end) = (Hour.Create(from), Hour.Create(to));
        if (start.IsFailure)
            return start.Error;

        return end.IsFailure ? end.Error : Create(start.Value, end.Value);
    }

    public static Shift FromStorage(TimeOnly from, TimeOnly to) => new(from, to);

    /// <summary>Whether it is inside a day of work.</summary>
    public bool FitsIn(DayLimits limits) =>
        StartMinute >= MinuteOf(limits.StartsAt) && EndMinute <= MinuteOf(limits.EndsAt) + MinutesOfADay;

    /// <summary>Whether it is over before that hour of its own day: then it is, whole, of the night before.</summary>
    public bool IsOverBy(TimeOnly hour) => EndMinute <= MinuteOf(hour);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{From:HH:mm}-{To:HH:mm}");

    private static int MinuteOf(TimeOnly time) => (time.Hour * 60) + time.Minute;

    private static bool IsWholeMinute(TimeOnly time) => time.Ticks % TimeSpan.TicksPerMinute == 0;
}
