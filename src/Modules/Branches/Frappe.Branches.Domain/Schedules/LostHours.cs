namespace Frappe.Branches.Domain.Schedules;

/// <summary>What a schedule loses when its branch becomes a food truck: what closes it stays.</summary>
/// <param name="Week">Whether it has a week, or one that comes.</param>
/// <param name="Dates">The special dates with hours of their own that did not pass.</param>
/// <param name="Periods">The periods with hours of their own that did not end.</param>
internal sealed record LostHours(bool Week, int Dates, int Periods);
