using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>Some days in a row that are closed, or that have hours of their own.</summary>
internal sealed record Period
{
    private Period(PeriodId id, DateOnly firstDay, DateOnly? lastDay, Hours? hours, ClosingReasonCode? reason)
    {
        Id = id;
        FirstDay = firstDay;
        LastDay = lastDay;
        Hours = hours;
        Reason = reason;
    }

    public PeriodId Id { get; private init; }

    public DateOnly FirstDay { get; private init; }

    /// <summary>None for a closure that nobody knows when ends.</summary>
    public DateOnly? LastDay { get; private init; }

    /// <summary>None when it is closed.</summary>
    [Auditable]
    public Hours? Hours { get; }

    /// <summary>Why it is closed, when somebody said it.</summary>
    public ClosingReasonCode? Reason { get; }

    public DaySpan Days => new(FirstDay, LastDay);

    public static Result<Period> Create(
        PeriodId id,
        DateOnly firstDay,
        DateOnly? lastDay,
        Hours? hours,
        ClosingReasonCode? reason = null
    )
    {
        if (lastDay < firstDay)
            return TimetableErrors.PeriodOrder;

        return hours is not null && lastDay is null
            ? TimetableErrors.PeriodWithNoEnd
            : new Period(id, firstDay, lastDay, hours, reason);
    }

    /// <summary>
    /// The same days for another branch, with an id of its own: changing one never changes the other.
    /// </summary>
    public Period ForAnother() => this with { Id = PeriodId.New() };

    /// <summary>
    /// This one, said in another way on a day after it began: what is left of it until the day before, and the new one
    /// from then on. One that only ends another day is the same one.
    /// </summary>
    public IReadOnlyList<Period> Becoming(Period said, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(said);
        return FirstDay >= today || (Reason == said.Reason && Equals(Hours, said.Hours))
            ? [said]
            : [this with { Id = PeriodId.New(), LastDay = today.AddDays(-1) }, said with { FirstDay = today }];
    }

    public bool Holds(DateOnly day) => FirstDay <= day && !(day > LastDay);

    /// <summary>Whether some day is of both.</summary>
    public bool Overlaps(DaySpan days)
    {
        ArgumentNullException.ThrowIfNull(days);
        return !(FirstDay > days.Last) && !(days.First > LastDay);
    }

    /// <summary>
    /// What is left of it when those days are of another one: what goes before, what goes after, both or nothing. The
    /// first piece is still this one, and another one is born with what comes after it.
    /// </summary>
    public IEnumerable<Period> Without(DaySpan days)
    {
        ArgumentNullException.ThrowIfNull(days);
        if (!Overlaps(days))
        {
            yield return this;
            yield break;
        }

        var hasBefore = FirstDay < days.First;
        if (hasBefore)
            yield return this with
            {
                LastDay = days.First.AddDays(-1),
            };

        if (days.Last is { } last && !(LastDay <= last))
            yield return this with
            {
                Id = hasBefore ? PeriodId.New() : Id,
                FirstDay = last.AddDays(1),
            };
    }
}
