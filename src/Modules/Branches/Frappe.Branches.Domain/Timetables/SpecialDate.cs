namespace Frappe.Branches.Domain.Timetables;

/// <summary>A day that is not like the others: its plan replaces the whole day.</summary>
internal sealed record SpecialDate(DateOnly Day, DayPlan Plan);
