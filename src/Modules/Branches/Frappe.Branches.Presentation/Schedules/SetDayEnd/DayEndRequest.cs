namespace Frappe.Branches.Presentation.Schedules.SetDayEnd;

/// <summary>When the day of work ends.</summary>
/// <param name="EndsAt">The hour of the next day, as <c>05:00</c>: noon at the latest.</param>
internal sealed record DayEndRequest(string EndsAt);
