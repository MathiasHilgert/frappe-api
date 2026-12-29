namespace Frappe.Branches.Domain.Timetables;

/// <summary>Hours that are loaded today and count from a day on.</summary>
internal sealed record NextHours(Hours Hours, DateOnly From);
