namespace Frappe.Branches.Contracts.Data;

/// <summary>The normal week from a day to come on. When that day comes nobody tells it again.</summary>
public sealed record NextHoursData(DateOnly From, HoursData Hours);
