namespace Frappe.Branches.Application.Holidays;

/// <summary>A holiday that nobody said anything of for a branch. Until somebody does, its normal hours count.</summary>
/// <param name="Calendar">The country or the division whose calendar lists it.</param>
/// <param name="Key">Its key in that calendar.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="Name">What it is called.</param>
internal sealed record ShownPendingHoliday(string Calendar, string Key, DateOnly Date, string Name);
