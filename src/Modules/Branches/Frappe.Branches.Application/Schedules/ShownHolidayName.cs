namespace Frappe.Branches.Application.Schedules;

/// <summary>The holiday a day was loaded for.</summary>
/// <param name="Calendar">The country or the division whose calendar lists it.</param>
/// <param name="Key">Its key in that calendar.</param>
internal sealed record ShownHolidayName(string Calendar, string Key);
