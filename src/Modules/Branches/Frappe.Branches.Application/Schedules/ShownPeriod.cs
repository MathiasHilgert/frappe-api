using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Some days in a row that are not like the others.</summary>
/// <param name="Id">What names it in its route.</param>
/// <param name="FirstDay">The first day of work.</param>
/// <param name="LastDay">The last one; none for a closure that nobody knows when ends.</param>
/// <param name="Hours">Its own week. None when it is closed.</param>
/// <param name="Reason">Why it is closed, when somebody said it: a code of <c>/v1/branch-options</c>.</param>
internal sealed record ShownPeriod(Guid Id, DateOnly FirstDay, DateOnly? LastDay, ShownHours? Hours, string? Reason)
{
    public static ShownPeriod Of(Period period)
    {
        ArgumentNullException.ThrowIfNull(period);
        return new(period.Id.Value, period.FirstDay, period.LastDay, ShownHours.Of(period.Hours), period.Reason?.Value);
    }
}
