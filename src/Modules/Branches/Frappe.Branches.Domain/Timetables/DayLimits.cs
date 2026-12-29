namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// What a shift of a day fits in: from the hour the day of work before it ends to the hour, of the next day, its own does.
/// Both are the same but on the day that changes.
/// </summary>
internal sealed record DayLimits(TimeOnly StartsAt, TimeOnly EndsAt)
{
    /// <summary>From its start to its end, since the midnight it starts with.</summary>
    public (int Start, int End) Minutes =>
        ((int)StartsAt.ToTimeSpan().TotalMinutes, (int)EndsAt.ToTimeSpan().TotalMinutes + (24 * 60));

    /// <summary>The ones of any day under a rule.</summary>
    public static DayLimits Of(DayRule rule) => new(rule.EndsAt, rule.EndsAt);
}
