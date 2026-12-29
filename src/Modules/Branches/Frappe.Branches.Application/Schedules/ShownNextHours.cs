namespace Frappe.Branches.Application.Schedules;

/// <summary>The normal week from a day to come on.</summary>
/// <param name="From">The first day of work it counts for.</param>
/// <param name="Hours">The week, whole.</param>
internal sealed record ShownNextHours(DateOnly From, ShownHours Hours);
