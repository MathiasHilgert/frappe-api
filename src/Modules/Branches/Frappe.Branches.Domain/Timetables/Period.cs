using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>Some days in a row that are closed, or that have hours of their own.</summary>
internal sealed record Period
{
    private Period(DateOnly firstDay, DateOnly? lastDay, Hours? hours)
    {
        FirstDay = firstDay;
        LastDay = lastDay;
        Hours = hours;
    }

    public DateOnly FirstDay { get; }

    /// <summary>None for a closure that nobody knows when ends.</summary>
    public DateOnly? LastDay { get; }

    /// <summary>None when it is closed.</summary>
    public Hours? Hours { get; }

    public DaySpan Days => new(FirstDay, LastDay);

    public static Result<Period> Create(DateOnly firstDay, DateOnly? lastDay, Hours? hours)
    {
        if (lastDay < firstDay)
            return TimetableErrors.PeriodOrder;

        return hours is not null && lastDay is null
            ? TimetableErrors.PeriodWithNoEnd
            : new Period(firstDay, lastDay, hours);
    }

    public bool Holds(DateOnly day) => FirstDay <= day && !(day > LastDay);
}
