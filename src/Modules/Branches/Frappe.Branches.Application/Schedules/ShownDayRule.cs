using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>What is about to change of the day of work.</summary>
/// <param name="From">The first day of work it counts for.</param>
/// <param name="TimeZone">The IANA time zone it is in from then on.</param>
/// <param name="DayEndsAt">The hour of the next day that its day of work ends from then on.</param>
internal sealed record ShownDayRule(DateOnly From, string TimeZone, string DayEndsAt)
{
    public static ShownDayRule Of(DayRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return new(rule.From, rule.Zone.Value, ShownShift.Text(rule.EndsAt));
    }
}
