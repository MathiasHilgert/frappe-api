namespace Frappe.Branches.Contracts.Data;

/// <summary>Some days in a row that are not like the others. A special date inside it goes before it.</summary>
/// <param name="FirstDay">The first day of work.</param>
/// <param name="LastDay">The last one; none for a closure that nobody knows when ends.</param>
/// <param name="Hours">Its own week. None when it is closed.</param>
public sealed record PeriodData(DateOnly FirstDay, DateOnly? LastDay, HoursData? Hours);
